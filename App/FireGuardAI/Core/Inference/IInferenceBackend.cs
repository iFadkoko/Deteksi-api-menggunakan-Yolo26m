using FireGuardAI.Core.Models;
using OpenCvSharp;

namespace FireGuardAI.Core.Inference;

public sealed record BackendOutput(
    List<DetectionResult> Detections,
    double PreprocessMs,
    double InferenceMs,
    double PostprocessMs);

public interface IInferenceBackend : IDisposable
{
    BackendType BackendType { get; }
    string DisplayName { get; }
    string DeviceName { get; }
    bool IsLoaded { get; }
    string ActiveModelPath { get; }

    void Load(string modelPath, int inputSize, string? deviceHint = null);
    BackendOutput Detect(Mat bgrFrame, float confThreshold, float iouThreshold, HashSet<int> enabledClasses);
    void Warmup(int runs = 2);
}
