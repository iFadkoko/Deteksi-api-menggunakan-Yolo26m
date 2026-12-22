using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FireGuardAI.Core.Models;

public enum PowerDischargeProfile
{
    AcPerformance,
    BalancedHybrid,
    BatteryEco
}

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    // First-Run & Hardware Calibration
    public bool FirstRunComplete { get; set; } = false;
    public bool UseDedicatedGpu { get; set; } = true;
    public PowerDischargeProfile PowerProfile { get; set; } = PowerDischargeProfile.AcPerformance;
    public int TargetFpsCeiling { get; set; } = 0; // 0 = Unlimited, 60, 30, 15
    public int CpuWorkerThreads { get; set; } = 0; // 0 = Auto
    public string LastCalibratedUtc { get; set; } = string.Empty;

    // Inference Engine & Theme
    public BackendType PreferredBackend { get; set; } = BackendType.Auto;
    public PlatformTheme AccentMode { get; set; } = PlatformTheme.Auto;
    public float ConfidenceThreshold { get; set; } = 0.25f;
    public float IouThreshold { get; set; } = 0.45f;
    public int InputSize { get; set; } = 640;
    public bool EnableFp16Cache { get; set; } = true;
    public string OpenVinoDevice { get; set; } = "AUTO";
    public string OnnxModelPath { get; set; } = string.Empty;
    public string OpenVinoModelPath { get; set; } = string.Empty;
    public string TensorRtModelPath { get; set; } = string.Empty;

    // Camera & Capture Settings
    public bool AutoProbeWebcamOnStartup { get; set; } = true;
    public int SelectedCameraIndex { get; set; } = 0;
    public int SelectedCameraWidth { get; set; } = 1280;
    public int SelectedCameraHeight { get; set; } = 720;
    public string LastRtspUrl { get; set; } = "rtsp://127.0.0.1:554/stream1";

    // Detection Class Filters
    public bool ShowFire { get; set; } = true;
    public bool ShowSmoke { get; set; } = true;
    public bool ShowLight { get; set; } = true;
    public bool ShowNonFire { get; set; } = false;

    // Alerts & Storage
    public bool AutoSnapshotOnFire { get; set; } = true;
    public bool AudibleHazardChime { get; set; } = false;
    public string SnapshotDirectory { get; set; } = @"Screenshots\AutoAlerts";
    public bool ShowHudOverlay { get; set; } = false;

    // Backward-compatible v1 property aliases (excluded from JSON to prevent duplicate keys)
    [JsonIgnore]
    public BackendType BackendMode
    {
        get => PreferredBackend;
        set => PreferredBackend = value;
    }

    [JsonIgnore]
    public PlatformTheme ThemeMode
    {
        get => AccentMode;
        set => AccentMode = value;
    }

    [JsonIgnore]
    public string ModelPath
    {
        get => OnnxModelPath;
        set => OnnxModelPath = value;
    }

    [JsonIgnore]
    public int CameraIndex
    {
        get => SelectedCameraIndex;
        set => SelectedCameraIndex = value;
    }

    [JsonIgnore]
    public bool AlertSoundEnabled
    {
        get => AudibleHazardChime;
        set => AudibleHazardChime = value;
    }

    public HashSet<int> GetEnabledClasses()
    {
        var set = new HashSet<int>();
        if (ShowFire) set.Add(0);
        if (ShowLight) set.Add(1);
        if (ShowNonFire) set.Add(2);
        if (ShowSmoke) set.Add(3);
        return set;
    }

    public string GetResolvedSnapshotDirectory()
    {
        if (string.IsNullOrWhiteSpace(SnapshotDirectory))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                "FireGuardAI",
                "Screenshots",
                "AutoAlerts");
        }

        if (Path.IsPathRooted(SnapshotDirectory))
        {
            return SnapshotDirectory;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "FireGuardAI",
            SnapshotDirectory);
    }

    public static string ConfigPath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "FireGuardAI");
            return Path.Combine(dir, "config.json");
        }
    }

    [JsonIgnore]
    public static string SettingsFilePath => ConfigPath;

    public static AppSettings Load(string? overridePath = null)
    {
        string targetPath = string.IsNullOrWhiteSpace(overridePath) ? ConfigPath : overridePath;
        try
        {
            if (File.Exists(targetPath))
            {
                var json = File.ReadAllText(targetPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.Sanitize();
                    return loaded;
                }
            }
        }
        catch
        {
            // Ignore malformed config and fall back to defaults.
        }
        return new AppSettings();
    }

    public void Save(string? overridePath = null)
    {
        string targetPath = string.IsNullOrWhiteSpace(overridePath) ? ConfigPath : overridePath;
        try
        {
            var fullPath = Path.GetFullPath(targetPath);
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(fullPath, json);
        }
        catch
        {
            // Best-effort persistence.
        }
    }

    public void ApplyRecommendedHardwarePreset(
        HardwareProfile hw,
        bool useDedicatedGpu,
        PowerDischargeProfile discharge)
    {
        UseDedicatedGpu = useDedicatedGpu;
        PowerProfile = discharge;
        LastCalibratedUtc = DateTime.UtcNow.ToString("O");

        bool canUseDgpu = useDedicatedGpu && hw.HasDedicatedGpu;

        switch (discharge)
        {
            case PowerDischargeProfile.BatteryEco:
                TargetFpsCeiling = 15;
                SelectedCameraWidth = 640;
                SelectedCameraHeight = 480;
                CpuWorkerThreads = Math.Clamp(Math.Max(2, hw.CpuCoreCount / 2), 1, Math.Max(1, hw.CpuThreadCount));
                OpenVinoDevice = "CPU";
                PreferredBackend = hw.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu;
                break;

            case PowerDischargeProfile.BalancedHybrid:
                TargetFpsCeiling = 30;
                SelectedCameraWidth = Math.Min(SelectedCameraWidth <= 0 ? 1280 : SelectedCameraWidth, 1280);
                SelectedCameraHeight = SelectedCameraWidth == 1280 ? 720 : Math.Min(SelectedCameraHeight <= 0 ? 720 : SelectedCameraHeight, 720);
                CpuWorkerThreads = 0; // Auto
                if (canUseDgpu)
                {
                    PreferredBackend = hw.GpuVendor == GpuVendor.Nvidia && hw.HasTensorRt
                        ? BackendType.TensorRt
                        : (hw.HasDirectMl ? BackendType.DirectML : (hw.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu));
                    OpenVinoDevice = "AUTO";
                }
                else
                {
                    PreferredBackend = hw.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu;
                    OpenVinoDevice = string.IsNullOrWhiteSpace(hw.IntegratedGpuName) ? "CPU" : "AUTO";
                }
                break;

            case PowerDischargeProfile.AcPerformance:
            default:
                TargetFpsCeiling = 0; // Unlimited
                if (SelectedCameraWidth <= 0 || SelectedCameraHeight <= 0)
                {
                    SelectedCameraWidth = 1280;
                    SelectedCameraHeight = 720;
                }
                CpuWorkerThreads = 0; // Auto (all cores)
                if (canUseDgpu)
                {
                    if (hw.GpuVendor == GpuVendor.Nvidia)
                    {
                        PreferredBackend = hw.HasTensorRt ? BackendType.TensorRt : BackendType.DirectML;
                    }
                    else if (hw.GpuVendor == GpuVendor.Amd)
                    {
                        PreferredBackend = hw.HasDirectMl ? BackendType.DirectML : BackendType.Cpu;
                    }
                    else if (hw.GpuVendor == GpuVendor.Intel)
                    {
                        PreferredBackend = hw.HasOpenVino ? BackendType.OpenVino : BackendType.DirectML;
                    }
                    else
                    {
                        PreferredBackend = hw.HasDirectMl ? BackendType.DirectML : (hw.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu);
                    }
                    OpenVinoDevice = "AUTO";
                }
                else
                {
                    PreferredBackend = hw.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu;
                    OpenVinoDevice = string.IsNullOrWhiteSpace(hw.IntegratedGpuName) ? "CPU" : "AUTO";
                }
                break;
        }
    }

    public void ResetToDefaults(HardwareProfile? hw = null)
    {
        ConfidenceThreshold = 0.25f;
        IouThreshold = 0.45f;
        InputSize = 640;
        AccentMode = PlatformTheme.Auto;
        ShowFire = true;
        ShowSmoke = true;
        ShowLight = true;
        ShowNonFire = false;
        AutoSnapshotOnFire = true;
        AudibleHazardChime = false;
        SnapshotDirectory = @"Screenshots\AutoAlerts";
        AutoProbeWebcamOnStartup = true;
        EnableFp16Cache = true;
        SelectedCameraIndex = 0;
        SelectedCameraWidth = 1280;
        SelectedCameraHeight = 720;
        ShowHudOverlay = false;

        if (hw != null)
        {
            ApplyRecommendedHardwarePreset(hw, hw.HasDedicatedGpu, hw.RecommendedPowerProfile);
        }
        else
        {
            UseDedicatedGpu = true;
            PowerProfile = PowerDischargeProfile.AcPerformance;
            PreferredBackend = BackendType.Auto;
            TargetFpsCeiling = 0;
            CpuWorkerThreads = 0;
            OpenVinoDevice = "AUTO";
        }
    }

    private void Sanitize()
    {
        ConfidenceThreshold = Math.Clamp(ConfidenceThreshold, 0.05f, 0.95f);
        IouThreshold = Math.Clamp(IouThreshold, 0.10f, 0.95f);
        if (InputSize != 320 && InputSize != 480 && InputSize != 640)
            InputSize = 640;
        if (TargetFpsCeiling < 0)
            TargetFpsCeiling = 0;
        if (CpuWorkerThreads < 0)
            CpuWorkerThreads = 0;
        if (SelectedCameraWidth < 320 || SelectedCameraHeight < 240)
        {
            SelectedCameraWidth = 1280;
            SelectedCameraHeight = 720;
        }
        if (string.IsNullOrWhiteSpace(OpenVinoDevice))
            OpenVinoDevice = "AUTO";
        if (string.IsNullOrWhiteSpace(SnapshotDirectory))
            SnapshotDirectory = @"Screenshots\AutoAlerts";
    }
}

public sealed record DetectionLogEntry(
    DateTime Timestamp,
    string Source,
    string ClassName,
    int ClassId,
    float Confidence,
    string Coordinates,
    string Backend,
    string Notes,
    string SnapshotPath = "")
{
    public string TimeText => Timestamp.ToString("HH:mm:ss");
    public string DateTimeText => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
    public string ConfidenceText => $"{Confidence * 100f:0.0}%";
    public string ClassUpper => ClassName.ToUpperInvariant();
    public string BadgeColorHex => YoloClasses.GetColorHex(ClassId);
}
