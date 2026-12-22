namespace FireGuardAI.Core.Models;

public sealed class HardwareProfile
{
    // GPU Information
    public string GpuName { get; set; } = "Standard Display Adapter";
    public GpuVendor GpuVendor { get; set; } = GpuVendor.Unknown;
    public bool HasDedicatedGpu { get; set; }
    public string DedicatedGpuName { get; set; } = string.Empty;
    public string IntegratedGpuName { get; set; } = string.Empty;
    public long GpuVramMb { get; set; }
    public string GpuDriverVersion { get; set; } = "Unknown";
    public List<string> AllGpus { get; set; } = new();

    // CPU Information
    public string CpuName { get; set; } = "Unknown CPU";
    public GpuVendor CpuVendor { get; set; } = GpuVendor.Unknown;
    public int CpuCoreCount { get; set; } = Math.Max(1, Environment.ProcessorCount / 2);
    public int CpuThreadCount { get; set; } = Environment.ProcessorCount;

    // Backward-compatible CPU core aliases
    public int PhysicalCores
    {
        get => CpuCoreCount;
        set => CpuCoreCount = value;
    }

    public int LogicalCores
    {
        get => CpuThreadCount;
        set => CpuThreadCount = value;
    }

    // System & OS
    public double TotalRamGb { get; set; }
    public string OsVersion { get; set; } = Environment.OSVersion.VersionString;

    // Acceleration Runtime Support
    public bool HasDirectMl { get; set; } = true;
    public bool HasCuda { get; set; }
    public string CudaVersion { get; set; } = "Not Installed";
    public bool HasTensorRt { get; set; }
    public bool HasOpenVino { get; set; }

    // Backward-compatible runtime aliases
    public bool HasDirectMlSupport
    {
        get => HasDirectMl;
        set => HasDirectMl = value;
    }

    public bool HasCudaToolkit
    {
        get => HasCuda;
        set => HasCuda = value;
    }

    public bool HasTensorRtRuntime
    {
        get => HasTensorRt;
        set => HasTensorRt = value;
    }

    public bool HasOpenVinoRuntime
    {
        get => HasOpenVino;
        set => HasOpenVino = value;
    }

    // Power & Battery Telemetry (via Win32 GetSystemPowerStatus)
    public bool IsOnAcPower { get; set; } = true;
    public bool HasBattery { get; set; }
    public int BatteryPercent { get; set; } = 100;
    public long ProbeElapsedMs { get; set; }

    // Recommendations
    public BackendType RecommendedBackend { get; set; } = BackendType.DirectML;
    public PlatformTheme RecommendedTheme { get; set; } = PlatformTheme.NvidiaGreen;

    public PowerDischargeProfile RecommendedPowerProfile =>
        HasBattery && !IsOnAcPower
            ? PowerDischargeProfile.BatteryEco
            : PowerDischargeProfile.AcPerformance;

    public string GpuVramText =>
        GpuVramMb >= 1024
            ? $"{GpuVramMb / 1024.0:0.#} GB VRAM"
            : (GpuVramMb > 0 ? $"{GpuVramMb} MB VRAM" : "Shared VRAM");

    public string CpuSummary => $"{TrimCpuName(CpuName)} ({CpuCoreCount}C/{CpuThreadCount}T)";

    public string PowerSummary => HasBattery
        ? (IsOnAcPower ? $"AC Power · Battery {BatteryPercent}%" : $"Battery Discharge · {BatteryPercent}%")
        : "AC Power (Desktop)";

    public string ShortHardwareBadge => GpuVendor switch
    {
        GpuVendor.Nvidia => $"{TrimGpuName(GpuName)}  •  CUDA/DirectML",
        GpuVendor.Amd => $"{TrimGpuName(GpuName)}  •  DirectML",
        GpuVendor.Intel => $"{TrimGpuName(GpuName)}  •  OpenVINO",
        _ => $"{TrimCpuName(CpuName)}  •  CPU"
    };

    public string RuntimeSummary
    {
        get
        {
            var items = new List<string>();
            if (HasDirectMl) items.Add("DirectML ✓");
            if (HasOpenVino) items.Add("OpenVINO ✓");
            if (HasTensorRt) items.Add("TensorRT ✓");
            else if (HasCuda) items.Add($"CUDA {CudaVersion} ✓");
            return items.Count > 0 ? string.Join("  ·  ", items) : "CPU Fallback";
        }
    }

    public static string TrimGpuName(string name)
        => name.Replace("NVIDIA GeForce ", "NVIDIA ", StringComparison.OrdinalIgnoreCase)
               .Replace("AMD Radeon ", "AMD ", StringComparison.OrdinalIgnoreCase)
               .Replace("Intel(R) ", "Intel ", StringComparison.OrdinalIgnoreCase)
               .Trim();

    public static string TrimCpuName(string name)
        => name.Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
               .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
               .Replace("Processor", "", StringComparison.OrdinalIgnoreCase)
               .Trim();
}
