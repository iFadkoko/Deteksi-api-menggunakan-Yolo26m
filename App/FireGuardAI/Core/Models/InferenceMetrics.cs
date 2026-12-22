namespace FireGuardAI.Core.Models;

public enum BackendType
{
    Auto,
    DirectML,
    OpenVino,
    TensorRt,
    Cpu
}

public enum PlatformTheme
{
    Auto,
    NvidiaGreen,
    AmdRed,
    IntelBlue
}

public enum GpuVendor
{
    Unknown,
    Nvidia,
    Amd,
    Intel
}

public enum FpsZone
{
    Critical, // < 5 FPS
    Caution,  // 5 - 30 FPS
    Nominal   // >= 30 FPS
}

public sealed class InferenceMetrics
{
    public double Fps { get; init; }
    public double InferenceMs { get; init; }
    public double PreprocessMs { get; init; }
    public double PostprocessMs { get; init; }
    public double TotalPipelineMs => PreprocessMs + InferenceMs + PostprocessMs;
    public string BackendDisplayName { get; init; } = "Not Loaded";
    public string DeviceName { get; init; } = "N/A";
    public BackendType ActiveBackendType { get; init; } = BackendType.Cpu;
    public long TotalFrames { get; init; }
    public int FireCount { get; init; }
    public int SmokeCount { get; init; }
    public int LightCount { get; init; }
    public int NonFireCount { get; init; }
    public int TotalDetections => FireCount + SmokeCount + LightCount + NonFireCount;
    public FpsZone CurrentFpsZone => GetFpsZone(Fps);

    public static FpsZone GetFpsZone(double fps)
    {
        if (fps < 5.0) return FpsZone.Critical;
        if (fps < 30.0) return FpsZone.Caution;
        return FpsZone.Nominal;
    }
}
