using System.Diagnostics;
using System.IO;
using FireGuardAI.Core.Models;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace FireGuardAI.Core.Inference.Backends;

public sealed class OnnxCpuBackend : IInferenceBackend
{
    private InferenceSession? _session;
    private string _inputName = "images";
    private int _inputSize = 640;
    private float[] _inputBuffer = Array.Empty<float>();

    public BackendType BackendType => BackendType.Cpu;
    public string DisplayName => "ONNX CPU";
    public string DeviceName => $"CPU ({Environment.ProcessorCount}T)";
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
            IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount),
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
