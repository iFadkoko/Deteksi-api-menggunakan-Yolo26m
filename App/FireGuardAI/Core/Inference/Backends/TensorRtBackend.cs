using System.Diagnostics;
using System.IO;
using FireGuardAI.Core.Models;
using JYPPX.CudaSharp;
using JYPPX.TensorRtSharp;
using JYPPX.TensorRtSharp.Shared.Interop;
using OpenCvSharp;

namespace FireGuardAI.Core.Inference.Backends;

/// <summary>
/// Native NVIDIA TensorRT 11.0 FP16/FP32 engine backend powered by JYPPX.TensorRT.CSharp.API.
/// - When given a serialized TensorRT engine (.engine / .plan) and TensorRT 11.0 + CUDA 13 runtime DLLs
///   are present, runs native GPU inference via pre-allocated pinned host buffers, device buffers,
///   and asynchronous CUDA streams (EnqueueAsync).
/// - When given an .onnx model or if native TensorRT initialization fails, transparently delegates
///   to DirectML on the NVIDIA GPU so end users never hit a crash.
/// </summary>
public sealed class TensorRtBackend : IInferenceBackend
{
    private readonly OnnxDirectMlBackend _directMlFallback = new();

    private TensorRtLogger? _logger;
    private TensorRtRuntime? _runtime;
    private TensorRtEngine? _engine;
    private TensorRtExecutionContext? _context;
    private CudaStream? _stream;
    private CudaPinnedMemory? _inputPinned;
    private CudaPinnedMemory? _outputPinned;
    private CudaMemory? _inputDevice;
    private CudaMemory? _outputDevice;

    private string _inputName = "images";
    private string _outputName = "output0";
    private int[] _inputShape = { 1, 3, 640, 640 };
    private int[] _outputShape = { 1, 8, 8400 };
    private float[] _inputBuffer = Array.Empty<float>();
    private float[] _outputBuffer = Array.Empty<float>();

    private bool _usingNativeTrt;
    private int _inputSize = 640;
    private string _displayName = "TensorRT (NVIDIA)";
    private string _deviceName = "NVIDIA GPU";

    public BackendType BackendType => BackendType.TensorRt;
    public string DisplayName => _displayName;
    public string DeviceName => _deviceName;
    public bool IsLoaded => _usingNativeTrt ? _context != null : _directMlFallback.IsLoaded;
    public string ActiveModelPath { get; private set; } = string.Empty;
    public bool IsUsingNativeTensorRt => _usingNativeTrt;
    public string? LastFallbackReason { get; private set; }

    public static string EngineCacheDirectory
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FireGuardAI",
                "trt_cache");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public void Load(string modelPath, int inputSize, string? deviceHint = null)
    {
        Dispose();

        _inputSize = inputSize;
        _deviceName = string.IsNullOrWhiteSpace(deviceHint) ? "NVIDIA GPU" : deviceHint;
        LastFallbackReason = null;
        _ = EngineCacheDirectory;

        bool isEngineFile = modelPath.EndsWith(".engine", StringComparison.OrdinalIgnoreCase)
                            || modelPath.EndsWith(".plan", StringComparison.OrdinalIgnoreCase);

        if (isEngineFile && File.Exists(modelPath))
        {
            try
            {
                LoadNativeTensorRt(modelPath);
                _usingNativeTrt = true;
                _displayName = "TensorRT FP16 (Native)";
                ActiveModelPath = modelPath;
                return;
            }
            catch (Exception ex)
            {
                LastFallbackReason = ex.Message;
                DisposeNativeTrt();
            }
        }
        else if (isEngineFile)
        {
            LastFallbackReason = $"TensorRT engine file not found: {modelPath}";
        }

        // Fallback to DirectML on NVIDIA GPU if ONNX exists or native TRT failed
        _usingNativeTrt = false;
        string fallbackOnnx = isEngineFile ? Path.ChangeExtension(modelPath, ".onnx") : modelPath;
        if (!File.Exists(fallbackOnnx))
            throw new InvalidOperationException(
                $"TensorRT failed ({LastFallbackReason ?? "no native engine"}) and fallback ONNX not found: {fallbackOnnx}");

        _directMlFallback.Load(fallbackOnnx, inputSize, _deviceName);
        _displayName = "DirectML (TRT Fallback)";
        ActiveModelPath = fallbackOnnx;
    }

    private void LoadNativeTensorRt(string enginePath)
    {
        _logger = new TensorRtLogger(TensorRtApiLine.TensorRt11);
        _runtime = new TensorRtRuntime(_logger);
        _engine = _runtime.DeserializeFromFile(enginePath);
        _context = _engine.CreateExecutionContext();
        _stream = new CudaStream();

        int ioCount = _engine.IOTensorCount;
        string? foundInput = null;
        string? foundOutput = null;

        for (int i = 0; i < ioCount; i++)
        {
            string name = _engine.GetIOTensorName(i);
            var mode = _engine.GetTensorIOMode(name);
            if (mode == TensorRtIOMode.Input && foundInput == null)
                foundInput = name;
            else if (mode == TensorRtIOMode.Output && foundOutput == null)
                foundOutput = name;
        }

        if (foundInput == null || foundOutput == null)
            throw new InvalidOperationException($"Engine missing IO tensors (found input={foundInput}, output={foundOutput}).");

        _inputName = foundInput;
        _outputName = foundOutput;

        var inDims = _engine.GetTensorShape(_inputName);
        _inputShape = inDims.Values.ToArray();
        if (_inputShape.Length == 4 && _inputShape[2] > 0 && _inputShape[3] > 0)
        {
            _inputSize = _inputShape[2];
        }
        else
        {
            _inputShape = new[] { 1, 3, _inputSize, _inputSize };
            _context.SetInputShape(_inputName, new TensorRtDims(_inputShape));
        }

        var outDims = _context.GetTensorShape(_outputName);
        _outputShape = outDims.Values.ToArray();
        if (_outputShape.Any(d => d <= 0))
        {
            outDims = _engine.GetTensorShape(_outputName);
            _outputShape = outDims.Values.ToArray();
        }

        int inCount = _inputShape.Aggregate(1, (a, b) => a * Math.Max(1, b));
        int outCount = _outputShape.Aggregate(1, (a, b) => a * Math.Max(1, b));

        int inBytes = inCount * sizeof(float);
        int outBytes = outCount * sizeof(float);

        _inputBuffer = new float[inCount];
        _outputBuffer = new float[outCount];

        _inputPinned = new CudaPinnedMemory(inBytes);
        _outputPinned = new CudaPinnedMemory(outBytes);
        _inputDevice = new CudaMemory(inBytes);
        _outputDevice = new CudaMemory(outBytes);

        _context.SetInputTensorAddress(_inputName, _inputDevice);
        _context.SetOutputTensorAddress(_outputName, _outputDevice);
    }

    public void Warmup(int runs = 3)
    {
        if (!_usingNativeTrt)
        {
            _directMlFallback.Warmup(runs);
            return;
        }
        if (_context == null) return;
        using var dummy = new Mat(_inputSize, _inputSize, MatType.CV_8UC3, new Scalar(114, 114, 114));
        var emptyClasses = new HashSet<int> { 0, 3 };
        for (int i = 0; i < runs; i++)
        {
            Detect(dummy, 0.9f, 0.45f, emptyClasses);
        }
    }

    public BackendOutput Detect(Mat bgrFrame, float confThreshold, float iouThreshold, HashSet<int> enabledClasses)
    {
        if (!_usingNativeTrt)
            return _directMlFallback.Detect(bgrFrame, confThreshold, iouThreshold, enabledClasses);

        if (_context == null || _stream == null || _inputPinned == null || _outputPinned == null || _inputDevice == null || _outputDevice == null)
            throw new InvalidOperationException("Native TensorRT backend is not loaded.");

        var sw = Stopwatch.StartNew();
        var lb = YoloPreprocessor.PrepareChwFloatBuffer(bgrFrame, _inputSize, _inputBuffer);
        double preMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        _inputPinned.CopyFrom(_inputBuffer);
        _inputDevice.CopyFromAsync(_inputPinned, _stream);
        _context.EnqueueAsync(_stream);
        _outputDevice.CopyToAsync(_outputPinned, _stream);
        _stream.Synchronize();
        _outputPinned.CopyTo(_outputBuffer);
        double infMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        var detections = YoloPostProcessor.DecodeAndNms(_outputBuffer, _outputShape, lb, confThreshold, iouThreshold, enabledClasses);
        double postMs = sw.Elapsed.TotalMilliseconds;

        return new BackendOutput(detections, preMs, infMs, postMs);
    }

    public void Dispose()
    {
        DisposeNativeTrt();
        _directMlFallback.Dispose();
    }

    private void DisposeNativeTrt()
    {
        _outputDevice?.Dispose(); _outputDevice = null;
        _inputDevice?.Dispose(); _inputDevice = null;
        _outputPinned?.Dispose(); _outputPinned = null;
        _inputPinned?.Dispose(); _inputPinned = null;
        _stream?.Dispose(); _stream = null;
        _context?.Dispose(); _context = null;
        _engine?.Dispose(); _engine = null;
        _runtime?.Dispose(); _runtime = null;
        _logger?.Dispose(); _logger = null;
    }
}
