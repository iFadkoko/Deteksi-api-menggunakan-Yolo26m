using System.Diagnostics;
using System.IO;
using FireGuardAI.Core.Inference.Backends;
using FireGuardAI.Core.Models;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace FireGuardAI.Core.Inference;

public sealed class InferenceEngineManager : IDisposable
{
    private readonly object _lock = new();
    private IInferenceBackend? _activeBackend;

    public BackendType RequestedMode { get; private set; } = BackendType.Auto;
    public BackendType ActiveBackendType => _activeBackend?.BackendType ?? BackendType.Cpu;
    public string ActiveDisplayName => _activeBackend?.DisplayName ?? "Not Loaded";
    public string ActiveDeviceName => _activeBackend?.DeviceName ?? "N/A";
    public bool IsLoaded => _activeBackend?.IsLoaded ?? false;
    public bool DedicatedGpuAllowed { get; private set; } = true;
    public int ActiveCpuWorkerThreads { get; private set; }
    public string LastStatusMessage { get; private set; } = "Engine idle.";

    public void LoadEngine(AppSettings settings, HardwareProfile hardware)
    {
        LoadEngine(
            settings.PreferredBackend,
            hardware,
            settings.OnnxModelPath,
            settings.OpenVinoModelPath,
            settings.TensorRtModelPath,
            settings.InputSize,
            settings.OpenVinoDevice,
            settings.UseDedicatedGpu,
            settings.CpuWorkerThreads);
    }

    public void LoadEngine(
        BackendType requestedMode,
        HardwareProfile hardware,
        string onnxModelPath,
        string openVinoModelPath,
        string tensorRtModelPath,
        int inputSize,
        string openVinoDevice = "AUTO",
        bool useDedicatedGpu = true,
        int cpuWorkerThreads = 0)
    {
        lock (_lock)
        {
            DisposeUnlocked();
            RequestedMode = requestedMode;
            DedicatedGpuAllowed = useDedicatedGpu;

            int effectiveThreads = cpuWorkerThreads > 0
                ? Math.Clamp(cpuWorkerThreads, 1, Math.Max(1, Environment.ProcessorCount))
                : Math.Max(1, Environment.ProcessorCount);
            ActiveCpuWorkerThreads = effectiveThreads;

            // Hint OpenVINO/OMP runtime thread cap when user specifies explicit CPU worker threads
            Environment.SetEnvironmentVariable(
                "OMP_NUM_THREADS",
                cpuWorkerThreads > 0 ? effectiveThreads.ToString() : null);

            BackendType[] attempts;
            string effectiveOvDevice = string.IsNullOrWhiteSpace(openVinoDevice) ? "AUTO" : openVinoDevice;

            if (!useDedicatedGpu)
            {
                // Disallow DirectML & TensorRT completely when dedicated GPU is disabled
                if (string.IsNullOrWhiteSpace(hardware.IntegratedGpuName)
                    || effectiveOvDevice.Equals("GPU", StringComparison.OrdinalIgnoreCase))
                {
                    effectiveOvDevice = "CPU";
                }

                attempts = requestedMode == BackendType.Cpu
                    ? new[] { BackendType.Cpu, BackendType.OpenVino }
                    : new[] { BackendType.OpenVino, BackendType.Cpu };
            }
            else
            {
                var target = requestedMode == BackendType.Auto ? hardware.RecommendedBackend : requestedMode;

                // Ordered fallback chain based on target preference
                attempts = target switch
                {
                    BackendType.TensorRt => new[] { BackendType.TensorRt, BackendType.DirectML, BackendType.OpenVino, BackendType.Cpu },
                    BackendType.OpenVino => new[] { BackendType.OpenVino, BackendType.DirectML, BackendType.Cpu },
                    BackendType.DirectML => new[] { BackendType.DirectML, BackendType.OpenVino, BackendType.Cpu },
                    BackendType.Cpu => new[] { BackendType.Cpu, BackendType.OpenVino },
                    _ => new[] { BackendType.DirectML, BackendType.OpenVino, BackendType.Cpu }
                };
            }

            Exception? lastError = null;

            foreach (var candidate in attempts)
            {
                try
                {
                    IInferenceBackend backend = candidate switch
                    {
                        BackendType.TensorRt => new TensorRtBackend(),
                        BackendType.OpenVino => new OpenVinoBackend(),
                        BackendType.DirectML => new OnnxDirectMlBackend(),
                        _ => cpuWorkerThreads > 0
                            ? new ThreadConfiguredCpuBackend(effectiveThreads)
                            : new OnnxCpuBackend()
                    };

                    string path = candidate switch
                    {
                        BackendType.OpenVino => File.Exists(openVinoModelPath) ? openVinoModelPath : onnxModelPath,
                        BackendType.TensorRt => File.Exists(tensorRtModelPath) ? tensorRtModelPath : onnxModelPath,
                        _ => onnxModelPath
                    };

                    string hint = candidate == BackendType.OpenVino
                        ? effectiveOvDevice
                        : hardware.GpuName;

                    backend.Load(path, inputSize, hint);
                    backend.Warmup(2);

                    _activeBackend = backend;
                    var extra = backend is TensorRtBackend trt && !trt.IsUsingNativeTensorRt && !string.IsNullOrEmpty(trt.LastFallbackReason)
                        ? $" [TRT fallback: {trt.LastFallbackReason}]"
                        : string.Empty;
                    var dgpuNote = !useDedicatedGpu ? " [dGPU Off · iGPU/CPU]" : string.Empty;
                    var threadNote = cpuWorkerThreads > 0 && (candidate == BackendType.Cpu || candidate == BackendType.OpenVino)
                        ? $" [{effectiveThreads}T]"
                        : string.Empty;

                    LastStatusMessage = $"Loaded {backend.DisplayName} using {Path.GetFileName(backend.ActiveModelPath)} ({inputSize}×{inputSize}){dgpuNote}{threadNote}{extra}";
                    return;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                }
            }

            LastStatusMessage = $"Failed to initialize any inference backend: {lastError?.Message}";
            throw new InvalidOperationException(LastStatusMessage, lastError);
        }
    }

    public BackendOutput Detect(Mat bgrFrame, float confThreshold, float iouThreshold, HashSet<int> enabledClasses)
    {
        lock (_lock)
        {
            if (_activeBackend == null || !_activeBackend.IsLoaded)
            {
                throw new InvalidOperationException("No inference backend is currently loaded.");
            }
            return _activeBackend.Detect(bgrFrame, confThreshold, iouThreshold, enabledClasses);
        }
    }

    public (double AvgPreMs, double AvgInfMs, double AvgPostMs, double AvgTotalMs, double PureGpuFps, double FullPipelineFps, List<DetectionResult> LastDetections) Benchmark(
        Mat bgrFrame, int iterations, float confThreshold, float iouThreshold, HashSet<int> enabledClasses)
    {
        lock (_lock)
        {
            if (_activeBackend == null || !_activeBackend.IsLoaded)
                throw new InvalidOperationException("No inference backend is currently loaded.");

            // Extra warmup so clocks settle
            for (int w = 0; w < 5; w++)
                _activeBackend.Detect(bgrFrame, confThreshold, iouThreshold, enabledClasses);

            double sumPre = 0, sumInf = 0, sumPost = 0;
            List<DetectionResult> last = new();
            for (int i = 0; i < iterations; i++)
            {
                var r = _activeBackend.Detect(bgrFrame, confThreshold, iouThreshold, enabledClasses);
                sumPre += r.PreprocessMs;
                sumInf += r.InferenceMs;
                sumPost += r.PostprocessMs;
                last = r.Detections;
            }

            double avgPre = sumPre / iterations;
            double avgInf = sumInf / iterations;
            double avgPost = sumPost / iterations;
            double avgTot = avgPre + avgInf + avgPost;
            double gpuFps = avgInf > 0 ? 1000.0 / avgInf : 0;
            double pipeFps = avgTot > 0 ? 1000.0 / avgTot : 0;
            return (avgPre, avgInf, avgPost, avgTot, gpuFps, pipeFps, last);
        }
    }

    public static (string OnnxPath, string OpenVinoPath, string TensorRtPath) DiscoverDefaultModelPaths()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidatesOnnx = new[]
        {
            Path.Combine(baseDir, "Models", "best.onnx"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "Models", "best.onnx")),
            @"D:\Coding2\fire and smoke\Deteksi-api-menggunakan-Yolo26m\Models\best.onnx"
        };

        var candidatesOv = new[]
        {
            Path.Combine(baseDir, "Models", "best_openvino_model", "best.xml"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "Models", "best_openvino_model", "best.xml")),
            @"D:\Coding2\fire and smoke\Deteksi-api-menggunakan-Yolo26m\Models\best_openvino_model\best.xml"
        };

        var candidatesTrt = new[]
        {
            Path.Combine(baseDir, "Models", "kaggle", "best.engine"),
            Path.Combine(baseDir, "Models", "best.engine"),
            @"D:\Coding2\fire and smoke\Deteksi-api-menggunakan-Yolo26m\Models\kaggle\weights\best.engine",
            @"D:\Coding2\fire and smoke\Deteksi-api-menggunakan-Yolo26m\Models\best.engine"
        };

        var onnx = candidatesOnnx.FirstOrDefault(File.Exists) ?? candidatesOnnx[0];
        var ov = candidatesOv.FirstOrDefault(File.Exists) ?? candidatesOv[0];
        var trt = candidatesTrt.FirstOrDefault(File.Exists) ?? candidatesTrt[0];
        return (onnx, ov, trt);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            DisposeUnlocked();
        }
    }

    private void DisposeUnlocked()
    {
        _activeBackend?.Dispose();
        _activeBackend = null;
    }

    /// <summary>
    /// ONNX CPU backend honoring explicit user-configured CPU worker thread count.
    /// </summary>
    private sealed class ThreadConfiguredCpuBackend : IInferenceBackend
    {
        private readonly int _workerThreads;
        private InferenceSession? _session;
        private string _inputName = "images";
        private int _inputSize = 640;
        private float[] _inputBuffer = Array.Empty<float>();

        public ThreadConfiguredCpuBackend(int workerThreads)
        {
            _workerThreads = Math.Clamp(workerThreads, 1, Math.Max(1, Environment.ProcessorCount));
        }

        public BackendType BackendType => BackendType.Cpu;
        public string DisplayName => $"ONNX CPU ({_workerThreads}T)";
        public string DeviceName => $"CPU ({_workerThreads}T)";
        public bool IsLoaded => _session != null;
        public string ActiveModelPath { get; private set; } = string.Empty;

        public void Load(string modelPath, int inputSize, string? deviceHint = null)
        {
            Dispose();
            if (!File.Exists(modelPath))
                throw new FileNotFoundException($"ONNX model file not found: {modelPath}", modelPath);

            _inputSize = inputSize;
            _inputBuffer = new float[1 * 3 * inputSize * inputSize];

            var opts = new SessionOptions
            {
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
                IntraOpNumThreads = _workerThreads,
                InterOpNumThreads = 1
            };

            _session = new InferenceSession(modelPath, opts);
            _inputName = _session.InputMetadata.Keys.FirstOrDefault() ?? "images";
            ActiveModelPath = modelPath;
        }

        public void Warmup(int runs = 1)
        {
            if (_session == null) return;
            using var dummy = new Mat(_inputSize, _inputSize, MatType.CV_8UC3, new Scalar(114, 114, 114));
            var emptyClasses = new HashSet<int> { 0, 3 };
            for (int i = 0; i < runs; i++)
            {
                Detect(dummy, 0.9f, 0.45f, emptyClasses);
            }
        }

        public BackendOutput Detect(Mat bgrFrame, float confThreshold, float iouThreshold, HashSet<int> enabledClasses)
        {
            if (_session == null)
                throw new InvalidOperationException("ONNX CPU backend is not loaded.");

            var sw = Stopwatch.StartNew();
            var lb = YoloPreprocessor.PrepareChwFloatBuffer(bgrFrame, _inputSize, _inputBuffer);
            double preMs = sw.Elapsed.TotalMilliseconds;

            sw.Restart();
            var tensor = new DenseTensor<float>(_inputBuffer, new[] { 1, 3, _inputSize, _inputSize });
            var inputs = new List<NamedOnnxValue>(1) { NamedOnnxValue.CreateFromTensor(_inputName, tensor) };
            using var results = _session.Run(inputs);
            double infMs = sw.Elapsed.TotalMilliseconds;

            sw.Restart();
            var outputValue = results.First().AsTensor<float>();
            var dims = outputValue.Dimensions.ToArray();
            var flat = outputValue is DenseTensor<float> dt
                ? dt.Buffer.Span
                : outputValue.ToArray().AsSpan();

            var detections = YoloPostProcessor.DecodeAndNms(flat, dims, lb, confThreshold, iouThreshold, enabledClasses);
            double postMs = sw.Elapsed.TotalMilliseconds;

            return new BackendOutput(detections, preMs, infMs, postMs);
        }

        public void Dispose()
        {
            _session?.Dispose();
            _session = null;
        }
    }
}
