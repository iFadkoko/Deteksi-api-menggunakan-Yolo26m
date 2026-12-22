using System.Diagnostics;
using System.IO;
using FireGuardAI.Core.Models;
using OpenCvSharp;
using Sdcb.OpenVINO;

namespace FireGuardAI.Core.Inference.Backends;

public sealed class OpenVinoBackend : IInferenceBackend
{
    private CompiledModel? _compiledModel;
    private InferRequest? _inferRequest;
    private int _inputSize = 640;
    private float[] _inputBuffer = Array.Empty<float>();
    private string _deviceName = "CPU";

    public BackendType BackendType => BackendType.OpenVino;
    public string DisplayName => $"OpenVINO ({_deviceName})";
    public string DeviceName => _deviceName;
    public bool IsLoaded => _inferRequest != null;
    public string ActiveModelPath { get; private set; } = string.Empty;

    public void Load(string modelPath, int inputSize, string? deviceHint = null)
    {
        Dispose();

        if (!File.Exists(modelPath))
            throw new FileNotFoundException($"OpenVINO model file (.xml or .onnx) not found: {modelPath}", modelPath);

        _inputSize = inputSize;
        var targetDevice = string.IsNullOrWhiteSpace(deviceHint) ? "AUTO" : deviceHint.ToUpperInvariant();

        using Model rawModel = OVCore.Shared.ReadModel(modelPath);

        // Reshape dynamic OpenVINO IR models (e.g. [?,3,?,?]) to static [1,3,inputSize,inputSize]
        var inputShape = new PartialShape(1, 3, inputSize, inputSize);
        rawModel.ReshapePrimaryInput(inputShape);

        // Try preferred device first, then gracefully fall back to CPU
        try
        {
            _compiledModel = OVCore.Shared.CompileModel(rawModel, targetDevice);
            _deviceName = targetDevice;
        }
        catch
        {
            _compiledModel = OVCore.Shared.CompileModel(rawModel, "CPU");
            _deviceName = "CPU";
        }

        _inferRequest = _compiledModel.CreateInferRequest();
        _inputBuffer = new float[1 * 3 * inputSize * inputSize];
        ActiveModelPath = modelPath;
    }

    public void Warmup(int runs = 2)
    {
        if (_inferRequest == null) return;
        using var dummy = new Mat(_inputSize, _inputSize, MatType.CV_8UC3, new Scalar(114, 114, 114));
        var emptyClasses = new HashSet<int> { 0, 3 };
        for (int i = 0; i < runs; i++)
        {
            Detect(dummy, 0.9f, 0.45f, emptyClasses);
        }
    }

    public BackendOutput Detect(Mat bgrFrame, float confThreshold, float iouThreshold, HashSet<int> enabledClasses)
    {
        if (_inferRequest == null)
            throw new InvalidOperationException("OpenVINO backend is not loaded.");

        var sw = Stopwatch.StartNew();
        var lb = YoloPreprocessor.PrepareChwFloatBuffer(bgrFrame, _inputSize, _inputBuffer);
        double preMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        using var inputTensor = Tensor.FromArray(_inputBuffer, new Shape(1, 3, _inputSize, _inputSize));
        _inferRequest.Inputs.Primary = inputTensor;
        _inferRequest.Run();
        double infMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        using var outputTensor = _inferRequest.Outputs.Primary;
        var outShape = outputTensor.Shape;
        int[] dims = new int[outShape.Rank];
        for (int i = 0; i < outShape.Rank; i++)
        {
            dims[i] = (int)outShape[i];
        }
        ReadOnlySpan<float> outData = outputTensor.GetData<float>();
        var detections = YoloPostProcessor.DecodeAndNms(outData, dims, lb, confThreshold, iouThreshold, enabledClasses);
        double postMs = sw.Elapsed.TotalMilliseconds;

        return new BackendOutput(detections, preMs, infMs, postMs);
    }

    public void Dispose()
    {
        _inferRequest?.Dispose();
        _inferRequest = null;
        _compiledModel?.Dispose();
        _compiledModel = null;
    }
}
