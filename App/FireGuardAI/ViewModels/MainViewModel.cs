using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FireGuardAI.Core.Hardware;
using FireGuardAI.Core.Inference;
using FireGuardAI.Core.Media;
using FireGuardAI.Core.Models;
using FireGuardAI.Themes;
using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;

namespace FireGuardAI.ViewModels;

public enum WorkspaceView
{
    LiveMonitor = 0,
    Cameras = 1,
    Telemetry = 2,
    Hardware = 3,
    Settings = 4
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly InferenceEngineManager _engine = new();
    private readonly FrameSourceManager _source = new();
    private AppSettings _settings;
    private string? _configOverridePath;
    private bool _simulateCameraProbe;
    private bool _isReadOnlyCliRun;
    private bool _isInitializing = true;

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private Mat? _lastAnnotatedFrame;
    private Mat? _lastRawFrame;
    private readonly object _frameLock = new();
    private readonly SemaphoreSlim _engineReloadLock = new(1, 1);
    private DateTime _lastAutoSnapshot = DateTime.MinValue;
    private DateTime _lastAlertChime = DateTime.MinValue;
    private DateTime _lastLogTime = DateTime.MinValue;
    private double _baseline640Fps = 48.2;

    [ObservableProperty] private HardwareProfile _hardware;

    public ObservableCollection<CameraDeviceInfo> CameraDevices { get; } = new();
    public ObservableCollection<CameraResolutionMode> ResolutionModes { get; } = new();
    public ObservableCollection<double> FpsHistory { get; } = new();
    public ObservableCollection<double> CompactFpsHistory { get; } = new();
    public ObservableCollection<DetectionLogEntry> EventLogs { get; } = new();
    public ObservableCollection<DetectionLogEntry> RecentLogs { get; } = new();

    public BackendType[] BackendChoices { get; } =
    {
        BackendType.Auto,
        BackendType.DirectML,
        BackendType.TensorRt,
        BackendType.OpenVino,
        BackendType.Cpu
    };

    public int[] InputSizeChoices { get; } = { 320, 480, 640 };
    public string[] OpenVinoDeviceChoices { get; } = { "AUTO", "CPU", "GPU" };

    // Navigation & Shell State
    [ObservableProperty] private WorkspaceView _activeWorkspace = WorkspaceView.LiveMonitor;
    [ObservableProperty] private bool _showFirstRunWizard;
    [ObservableProperty] private bool _showRtspInputBar;
    [ObservableProperty] private string _activeSourceTab = "WEBCAM";
    [ObservableProperty] private string _statusMessage = "Initializing FireGuard AI v2...";
    [ObservableProperty] private bool _isBusy;

    // Frame & Clean Viewport State
    [ObservableProperty] private ImageSource? _currentFrameImage;
    [ObservableProperty] private bool _isStreaming;
    [ObservableProperty] private bool _hasFrame;
    [ObservableProperty] private bool _isFireAlertActive;
    [ObservableProperty] private string _fireAlertHeadline = "NO FIRE — SCENE CLEAR";
    [ObservableProperty] private string _fireAlertSubtext = "0 ALERTS · MONITORING ACTIVE";
    [ObservableProperty] private string _camerasStatusHeadline = "NO FIRE — CLEAR";
    [ObservableProperty] private string _camerasStatusDetail = "0 ALERTS";
    [ObservableProperty] private string _sourceBadgeText = "IDLE  //  NO ACTIVE SOURCE";
    [ObservableProperty] private string _sourceShortName = "CAM-01";

    // Live Telemetry KPIs
    [ObservableProperty] private double _currentFpsValue;
    [ObservableProperty] private string _fpsText = "0.0";
    [ObservableProperty] private string _fpsMinText = "0.0";
    [ObservableProperty] private string _fpsAvgText = "0.0";
    [ObservableProperty] private string _fpsMaxText = "0.0";
    [ObservableProperty] private string _inferenceMsText = "0.0 ms";
    [ObservableProperty] private string _latencyShortText = "0.0ms";
    [ObservableProperty] private string _pipelineMsText = "Pre: 0.0 | Post: 0.0 ms";
    [ObservableProperty] private string _activeBackendName = "DirectML";
    [ObservableProperty] private string _activeBackendShort = "DIRECTML";
    [ObservableProperty] private string _activeDeviceName = "Detecting...";
    [ObservableProperty] private string _activeDeviceShort = "GPU";
    [ObservableProperty] private int _fireCount;
    [ObservableProperty] private int _smokeCount;
    [ObservableProperty] private int _lightCount;
    [ObservableProperty] private int _nonFireCount;
    [ObservableProperty] private string _maxFireConfText = "CONF 0%";
    [ObservableProperty] private string _maxSmokeConfText = "CONF 0%";
    [ObservableProperty] private long _totalFrames;

    // Backend Badges
    [ObservableProperty] private string _directMlBadge = "READY";
    [ObservableProperty] private string _openVinoBadge = "READY";
    [ObservableProperty] private string _tensorRtBadge = "OPTIONAL SDK";
    [ObservableProperty] private string _cpuBadge = "FALLBACK";

    // Active Settings Bound to UI
    [ObservableProperty] private bool _useDedicatedGpu = true;
    [ObservableProperty] private PowerDischargeProfile _selectedPowerProfile = PowerDischargeProfile.AcPerformance;
    [ObservableProperty] private int _targetFpsCeiling;
    [ObservableProperty] private int _cpuWorkerThreads;
    [ObservableProperty] private bool _autoProbeWebcamOnStartup = true;
    [ObservableProperty] private BackendType _selectedBackend = BackendType.Auto;
    [ObservableProperty] private PlatformTheme _selectedTheme = PlatformTheme.Auto;
    [ObservableProperty] private float _confidenceThreshold = 0.25f;
    [ObservableProperty] private float _iouThreshold = 0.45f;
    [ObservableProperty] private int _selectedInputSize = 640;
    [ObservableProperty] private string _selectedOpenVinoDevice = "AUTO";
    [ObservableProperty] private bool _enableFp16Cache = true;
    [ObservableProperty] private bool _showFire = true;
    [ObservableProperty] private bool _showSmoke = true;
    [ObservableProperty] private bool _showLight = true;
    [ObservableProperty] private bool _showNonFire = false;
    [ObservableProperty] private bool _alertSoundEnabled = false;
    [ObservableProperty] private bool _autoSnapshotOnFire = true;
    [ObservableProperty] private string _snapshotDirectory = @"Screenshots\AutoAlerts";
    [ObservableProperty] private string _onnxModelPath = string.Empty;
    [ObservableProperty] private string _openVinoModelPath = string.Empty;
    [ObservableProperty] private string _tensorRtModelPath = string.Empty;
    [ObservableProperty] private string _rtspUrl = "rtsp://127.0.0.1:554/stream1";
    [ObservableProperty] private string _lastCalibratedText = "Not calibrated";

    // Camera Matrix State
    [ObservableProperty] private CameraDeviceInfo? _selectedCameraDevice;
    [ObservableProperty] private CameraResolutionMode? _selectedResolutionMode;
    [ObservableProperty] private int _selectedCameraWidth = 1280;
    [ObservableProperty] private int _selectedCameraHeight = 720;
    [ObservableProperty] private int _supportedModesCount;
    [ObservableProperty] private int _unsupportedModesCount;
    [ObservableProperty] private bool _isProbingCamera;
    [ObservableProperty] private string _negotiatedApiText = "Pending Probe";
    [ObservableProperty] private string _negotiatedModeText = "No Active Mode";
    [ObservableProperty] private string _negotiatedFormatText = "—";
    [ObservableProperty] private string _negotiatedBandwidthText = "—";
    [ObservableProperty] private string _negotiatedLetterboxText = "—";

    // First-Run Wizard State
    [ObservableProperty] private bool _wizardUseDedicatedGpu = true;
    [ObservableProperty] private PowerDischargeProfile _wizardPowerProfile = PowerDischargeProfile.AcPerformance;
    [ObservableProperty] private string _wizardSummaryBackend = "ONNX DirectML (DX12 GPU)";
    [ObservableProperty] private string _wizardSummaryDevice = "Detecting GPU...";
    [ObservableProperty] private string _wizardSummaryTensor = "640 × 640 · FP32/FP16 Auto";
    [ObservableProperty] private string _wizardSummaryFpsCeiling = "UNLIMITED (>=30 FPS Nominal)";
    [ObservableProperty] private string _wizardSummaryTheme = "AUTO-DETECT";
    [ObservableProperty] private string _wizardSummaryPersistence = "config.json (firstRunComplete: true)";

    // Theme Quick-Switch Booleans
    [ObservableProperty] private bool _isThemeAuto;
    [ObservableProperty] private bool _isThemeNvidia;
    [ObservableProperty] private bool _isThemeAmd;
    [ObservableProperty] private bool _isThemeIntel;

    // Computed Display Properties
    public string TopBreadcrumbText => ActiveWorkspace switch
    {
        WorkspaceView.LiveMonitor => $"LIVE MONITOR  //  {SourceBadgeText}",
        WorkspaceView.Cameras => "CAMERAS  //  RESOLUTION CAPABILITY MATRIX (4K UHD -> 320×240)",
        WorkspaceView.Telemetry => "TELEMETRY  //  REAL-TIME DETECTION LOGS & THROUGHPUT ANALYTICS",
        WorkspaceView.Hardware => "HARDWARE  //  HOST DIAGNOSTICS & MULTI-BACKEND ACCELERATION",
        WorkspaceView.Settings => "SETTINGS  //  ACTIVE HARDWARE, ENGINE & SYSTEM CONFIGURATION",
        _ => "FIREGUARD AI V2"
    };

    public string TopBackendDeviceBadge => $"{ActiveBackendShort} · {ActiveDeviceShort}";
    public string ActiveBackendKpiName => _engine.IsLoaded
        ? _engine.ActiveBackendType switch
        {
            BackendType.DirectML => "DirectML",
            BackendType.TensorRt => "TensorRT",
            BackendType.OpenVino => "OpenVINO",
            BackendType.Cpu => "CPU x64",
            _ => ActiveBackendName
        }
        : "DirectML";
    public string SidebarGpuTitle => ShortGpuName(Hardware.GpuName);
    public string SidebarCpuShort => ShortCpuName(Hardware.CpuName);
    public string SidebarProfileLine => $"dGPU: {(UseDedicatedGpu ? "YES" : "NO")} · {ActiveBackendKpiName}";
    public string SidebarPowerLine => SelectedPowerProfile switch
    {
        PowerDischargeProfile.AcPerformance => "PWR: AC PERFORMANCE",
        PowerDischargeProfile.BalancedHybrid => "PWR: BALANCED (30 FPS)",
        PowerDischargeProfile.BatteryEco => "PWR: BATTERY ECO (15 FPS)",
        _ => "PWR: AC PERFORMANCE"
    };
    public string PowerProfileShortName => SelectedPowerProfile switch
    {
        PowerDischargeProfile.AcPerformance => "AC Performance",
        PowerDischargeProfile.BalancedHybrid => "Balanced Hybrid",
        PowerDischargeProfile.BatteryEco => "Battery Eco",
        _ => "AC Performance"
    };
    public string ActiveResolutionApplyText => $"APPLY {SelectedCameraWidth}×{SelectedCameraHeight} TO LIVE MONITOR";
    public string CpuThreadsDisplay => CpuWorkerThreads <= 0
        ? $"{Hardware.CpuThreadCount} THREADS (AUTO)"
        : $"{CpuWorkerThreads} THREADS (MANUAL)";
    public string InputTensorSummary => $"{SelectedInputSize}×{SelectedInputSize} Tensor";
    public string ConfigPathDisplay => string.IsNullOrWhiteSpace(_configOverridePath)
        ? @"%AppData%\FireGuardAI\config.json"
        : _configOverridePath;
    public string ConfigPersistenceLine =>
        $"firstRunComplete: {(_settings.FirstRunComplete ? "true" : "false")}  ·  Last calibrated: {LastCalibratedText}";
    public string HardwareProbeMsText => $"PROBED · {Math.Max(1, Hardware.ProbeElapsedMs)} MS";
    public string HardwareCpuDetail => $"{Hardware.CpuCoreCount} Cores · {Hardware.CpuThreadCount} Threads · {Hardware.TotalRamGb} GB RAM";
    public string HardwareGpuDetail => Hardware.GpuVramMb > 0
        ? $"{Hardware.GpuVramMb} MB VRAM · Driver {Hardware.GpuDriverVersion}"
        : $"Driver {Hardware.GpuDriverVersion}";
    public string HardwareRuntimesLine
    {
        get
        {
            var list = new List<string>();
            if (Hardware.HasDirectMl) list.Add("DirectML");
            if (Hardware.HasCuda || Hardware.HasTensorRt) list.Add("CUDA/TRT");
            if (Hardware.HasOpenVino) list.Add("OpenVINO");
            if (list.Count == 0) list.Add("CPU x64");
            return string.Join(" · ", list);
        }
    }
    public string HardwareRuntimesSubtext => Hardware.HasTensorRt
        ? "DX12 12_1 · FP16 TensorRT Ready"
        : (Hardware.HasDirectMl ? "DX12 12_1 · FP16 Capable" : "x64 AVX2 · Portable Runtime");
    public string DirectMlSubtitle => ActiveBackendName.Contains("DirectML", StringComparison.OrdinalIgnoreCase) && TotalFrames > 0
        ? $"Universal DX12 GPU · best.onnx · {InferenceMsText}"
        : "Universal DX12 GPU · best.onnx";
    public string TensorRtSubtitle => Hardware.HasTensorRt
        ? "FP16 Engine Cache · Ultra-Low Latency"
        : "Requires TensorRT 11.0 / CUDA DLLs + best.engine";
    public string OpenVinoSubtitle => $"Intel CPU / iGPU · best.xml (IR v11) · {SelectedOpenVinoDevice}";
    public string CpuSubtitle => $"Multi-Thread x64 · {CpuThreadsDisplay} · 100% Portable";

    public string OnnxModelDisplayPath
    {
        get => ToFriendlyModelPath(OnnxModelPath);
        set => OnnxModelPath = ResolveModelPath(value);
    }

    public string OpenVinoModelDisplayPath
    {
        get => ToFriendlyModelPath(OpenVinoModelPath);
        set => OpenVinoModelPath = ResolveModelPath(value);
    }

    public string TensorRtModelDisplayPath
    {
        get => ToFriendlyModelPath(TensorRtModelPath);
        set => TensorRtModelPath = ResolveModelPath(value);
    }

    private static string ResolveModelPath(string inputPath)
    {
        if (string.IsNullOrWhiteSpace(inputPath)) return string.Empty;
        string trimmed = inputPath.Trim();
        if (Path.IsPathRooted(trimmed)) return trimmed;
        try
        {
            string underApp = Path.Combine(AppContext.BaseDirectory, trimmed);
            if (File.Exists(underApp)) return underApp;
            string full = Path.GetFullPath(trimmed);
            if (File.Exists(full)) return full;
            return underApp;
        }
        catch
        {
            return trimmed;
        }
    }

    private static string ToFriendlyModelPath(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return string.Empty;
        try
        {
            string baseDir = AppContext.BaseDirectory;
            if (fullPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetRelativePath(baseDir, fullPath);
            }
            int idx = fullPath.IndexOf(@"\Models\", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return fullPath[(idx + 1)..];
            }
        }
        catch
        {
            // Keep original path on any formatting edge case
        }
        return fullPath;
    }
    public string ProbeModesTotalText => $"DEVICE PROBED: {ResolutionModes.Count} MODES";
    public string ProbeSupportedText => $"{SupportedModesCount} SUPPORTED";
    public string ProbeUnsupportedText => $"{UnsupportedModesCount} UNSUPPORTED (HARDWARE LIMIT)";
    public string StreamToggleLabel => IsStreaming ? "STOP FEED" : "START WEBCAM";

    public MainViewModel()
    {
        _configOverridePath = App.CliArgs.TryGetValue("config", out var cfgPath) && !string.IsNullOrWhiteSpace(cfgPath)
            ? cfgPath
            : null;
        _simulateCameraProbe = App.CliArgs.ContainsKey("simulate-camera-probe");

        _hardware = HardwareDetector.Detect();
        _settings = AppSettings.Load(_configOverridePath);

        LoadSettingsIntoViewModel(_settings);

        // Initialize First-Run Wizard state from persisted settings
        WizardUseDedicatedGpu = _settings.FirstRunComplete ? _settings.UseDedicatedGpu : Hardware.HasDedicatedGpu;
        WizardPowerProfile = _settings.FirstRunComplete ? _settings.PowerProfile : Hardware.RecommendedPowerProfile;
        ShowFirstRunWizard = !_settings.FirstRunComplete;
        RefreshWizardSummary();

        // Populate camera devices list
        RefreshCameraDeviceList();
        UpdateAllComputedLabels();
        ApplyThemeSelection(SelectedTheme);

        _isInitializing = false;
    }

    private void LoadSettingsIntoViewModel(AppSettings s)
    {
        var (defaultOnnx, defaultOv, defaultTrt) = InferenceEngineManager.DiscoverDefaultModelPaths();

        OnnxModelPath = !string.IsNullOrWhiteSpace(s.OnnxModelPath) && File.Exists(s.OnnxModelPath)
            ? s.OnnxModelPath
            : defaultOnnx;
        OpenVinoModelPath = !string.IsNullOrWhiteSpace(s.OpenVinoModelPath) && File.Exists(s.OpenVinoModelPath)
            ? s.OpenVinoModelPath
            : defaultOv;
        TensorRtModelPath = !string.IsNullOrWhiteSpace(s.TensorRtModelPath) && File.Exists(s.TensorRtModelPath)
            ? s.TensorRtModelPath
            : defaultTrt;

        UseDedicatedGpu = s.UseDedicatedGpu;
        SelectedPowerProfile = s.PowerProfile;
        TargetFpsCeiling = s.TargetFpsCeiling;
        CpuWorkerThreads = s.CpuWorkerThreads;
        AutoProbeWebcamOnStartup = s.AutoProbeWebcamOnStartup;
        SelectedBackend = s.PreferredBackend;
        SelectedTheme = s.AccentMode;
        ConfidenceThreshold = s.ConfidenceThreshold;
        IouThreshold = s.IouThreshold;
        SelectedInputSize = InputSizeChoices.Contains(s.InputSize) ? s.InputSize : 640;
        SelectedOpenVinoDevice = string.IsNullOrWhiteSpace(s.OpenVinoDevice) ? "AUTO" : s.OpenVinoDevice;
        EnableFp16Cache = s.EnableFp16Cache;
        ShowFire = s.ShowFire;
        ShowSmoke = s.ShowSmoke;
        ShowLight = s.ShowLight;
        ShowNonFire = s.ShowNonFire;
        AlertSoundEnabled = s.AudibleHazardChime;
        AutoSnapshotOnFire = s.AutoSnapshotOnFire;
        SnapshotDirectory = string.IsNullOrWhiteSpace(s.SnapshotDirectory) ? @"Screenshots\AutoAlerts" : s.SnapshotDirectory;
        RtspUrl = s.LastRtspUrl;
        SelectedCameraWidth = s.SelectedCameraWidth >= 320 ? s.SelectedCameraWidth : 1280;
        SelectedCameraHeight = s.SelectedCameraHeight >= 240 ? s.SelectedCameraHeight : 720;
        LastCalibratedText = FormatCalibratedTimestamp(s.LastCalibratedUtc);
        _source.TargetFpsCeiling = TargetFpsCeiling;
    }

    private static string FormatCalibratedTimestamp(string utcStr)
    {
        if (string.IsNullOrWhiteSpace(utcStr)) return "Not calibrated";
        if (DateTime.TryParse(utcStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
            return dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        return utcStr;
    }

    private void RefreshCameraDeviceList()
    {
        CameraDevices.Clear();
        var list = CameraCapabilityProber.EnumerateCameras(_simulateCameraProbe);
        foreach (var cam in list)
            CameraDevices.Add(cam);

        SelectedCameraDevice = CameraDevices.FirstOrDefault(c => c.Index == _settings.SelectedCameraIndex)
            ?? CameraDevices.FirstOrDefault();
    }

    public async Task InitializeAsync(Dictionary<string, string> cliArgs)
    {
        _simulateCameraProbe = cliArgs.ContainsKey("simulate-camera-probe");

        // CLI overrides
        if (cliArgs.TryGetValue("backend", out var bArg))
        {
            SelectedBackend = bArg.ToLowerInvariant() switch
            {
                "directml" => BackendType.DirectML,
                "openvino" => BackendType.OpenVino,
                "tensorrt" => BackendType.TensorRt,
                "cpu" => BackendType.Cpu,
                _ => BackendType.Auto
            };
        }

        if (cliArgs.TryGetValue("theme", out var tArg))
        {
            SelectedTheme = tArg.ToLowerInvariant() switch
            {
                "nvidia" => PlatformTheme.NvidiaGreen,
                "amd" => PlatformTheme.AmdRed,
                "intel" => PlatformTheme.IntelBlue,
                _ => PlatformTheme.Auto
            };
        }

        if (cliArgs.TryGetValue("conf", out var cArg) &&
            float.TryParse(cArg, NumberStyles.Float, CultureInfo.InvariantCulture, out var confVal))
        {
            ConfidenceThreshold = Math.Clamp(confVal, 0.05f, 0.95f);
        }

        if (cliArgs.TryGetValue("model", out var modelArg) && File.Exists(modelArg))
        {
            if (modelArg.EndsWith(".engine", StringComparison.OrdinalIgnoreCase) ||
                modelArg.EndsWith(".plan", StringComparison.OrdinalIgnoreCase))
                TensorRtModelPath = modelArg;
            else if (modelArg.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                OpenVinoModelPath = modelArg;
            else
                OnnxModelPath = modelArg;
        }

        // Legacy --tab and v2 --view routing
        if (cliArgs.TryGetValue("view", out var viewArg))
        {
            switch (viewArg.ToLowerInvariant())
            {
                case "wizard":
                    ShowFirstRunWizard = true;
                    ActiveWorkspace = WorkspaceView.LiveMonitor;
                    break;
                case "cameras":
                case "camera":
                case "matrix":
                    ActiveWorkspace = WorkspaceView.Cameras;
                    break;
                case "telemetry":
                case "logs":
                    ActiveWorkspace = WorkspaceView.Telemetry;
                    break;
                case "hardware":
                case "hw":
                    ActiveWorkspace = WorkspaceView.Hardware;
                    break;
                case "settings":
                    ActiveWorkspace = WorkspaceView.Settings;
                    break;
                default:
                    ActiveWorkspace = WorkspaceView.LiveMonitor;
                    break;
            }
        }
        else if (cliArgs.TryGetValue("tab", out var tabArg))
        {
            ActiveWorkspace = tabArg.ToLowerInvariant() switch
            {
                "hardware" => WorkspaceView.Hardware,
                "logs" => WorkspaceView.Telemetry,
                "cameras" => WorkspaceView.Cameras,
                "settings" => WorkspaceView.Settings,
                _ => WorkspaceView.LiveMonitor
            };
        }

        if (cliArgs.ContainsKey("show-wizard"))
            ShowFirstRunWizard = true;
        else if (cliArgs.ContainsKey("skip-wizard"))
            ShowFirstRunWizard = false;

        _isReadOnlyCliRun = cliArgs.ContainsKey("screenshot") || cliArgs.ContainsKey("benchmark");

        // Load inference engine (do not overwrite FirstRunComplete config if we are only showing wizard or taking a screenshot)
        await ReloadEngineAsync(persistSettings: !_isReadOnlyCliRun && !ShowFirstRunWizard);

        // Probe camera modes when entering Cameras view, when AutoProbeWebcamOnStartup is enabled, or when simulated
        if (ActiveWorkspace == WorkspaceView.Cameras || _simulateCameraProbe || AutoProbeWebcamOnStartup)
        {
            await ProbeCameraHardwareAsync();
        }

        if (cliArgs.TryGetValue("demo-image", out var demoImg) && File.Exists(demoImg))
        {
            await RunSingleImageAsync(demoImg, seedThroughputCurve: true);

            if (cliArgs.TryGetValue("benchmark", out var bCountStr) &&
                int.TryParse(bCountStr, out int bCount) && bCount > 0)
            {
                await RunBenchmarkAsync(demoImg, bCount, cliArgs.GetValueOrDefault("bench-out"));
            }
        }
        else if (ActiveWorkspace == WorkspaceView.Telemetry && EventLogs.Count == 0)
        {
            AddLogEntry("SYSTEM", "clear", 2, 1.0f, "-", ActiveBackendName, "FireGuard AI v2 engine initialized.");
        }

        // Ensure compact chart on Cameras view has realistic probe transition data if empty
        if (CompactFpsHistory.Count == 0 && ActiveWorkspace == WorkspaceView.Cameras)
        {
            SeedCameraTransitionCurve();
        }

        UpdateAllComputedLabels();
    }

    // ==================== PROPERTY CHANGE HOOKS ====================

    partial void OnActiveWorkspaceChanged(WorkspaceView value)
    {
        OnPropertyChanged(nameof(TopBreadcrumbText));
        if (value == WorkspaceView.Cameras && ResolutionModes.Count == 0)
        {
            _ = ProbeCameraHardwareAsync();
        }
    }

    partial void OnSourceBadgeTextChanged(string value) => OnPropertyChanged(nameof(TopBreadcrumbText));
    partial void OnIsStreamingChanged(bool value) => OnPropertyChanged(nameof(StreamToggleLabel));
    partial void OnSelectedThemeChanged(PlatformTheme value)
    {
        ApplyThemeSelection(value);
        RefreshWizardSummary();
        if (!_isInitializing) PersistSettings();
    }

    partial void OnSelectedInputSizeChanged(int value)
    {
        OnPropertyChanged(nameof(InputTensorSummary));
        UpdateNegotiatedDiagnostics();
        if (!_isInitializing && _engine.IsLoaded)
        {
            _ = ReloadEngineAsync(persistSettings: true);
        }
    }

    partial void OnUseDedicatedGpuChanged(bool value)
    {
        OnPropertyChanged(nameof(SidebarProfileLine));
        if (!value && (SelectedBackend == BackendType.DirectML || SelectedBackend == BackendType.TensorRt))
        {
            SelectedBackend = Hardware.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu;
        }
    }

    partial void OnSelectedPowerProfileChanged(PowerDischargeProfile value)
    {
        if (!_isInitializing)
        {
            TargetFpsCeiling = value switch
            {
                PowerDischargeProfile.AcPerformance => 0,
                PowerDischargeProfile.BalancedHybrid => 30,
                PowerDischargeProfile.BatteryEco => 15,
                _ => 0
            };
        }
        OnPropertyChanged(nameof(SidebarPowerLine));
        OnPropertyChanged(nameof(PowerProfileShortName));
    }

    partial void OnTargetFpsCeilingChanged(int value)
    {
        _source.TargetFpsCeiling = Math.Max(0, value);
    }

    partial void OnCpuWorkerThreadsChanged(int value)
    {
        OnPropertyChanged(nameof(CpuThreadsDisplay));
        OnPropertyChanged(nameof(CpuSubtitle));
    }

    partial void OnOnnxModelPathChanged(string value) => OnPropertyChanged(nameof(OnnxModelDisplayPath));
    partial void OnOpenVinoModelPathChanged(string value) => OnPropertyChanged(nameof(OpenVinoModelDisplayPath));
    partial void OnTensorRtModelPathChanged(string value) => OnPropertyChanged(nameof(TensorRtModelDisplayPath));
    partial void OnSnapshotDirectoryChanged(string value) => _settings.SnapshotDirectory = value;

    partial void OnSelectedCameraWidthChanged(int value) => OnPropertyChanged(nameof(ActiveResolutionApplyText));
    partial void OnSelectedCameraHeightChanged(int value) => OnPropertyChanged(nameof(ActiveResolutionApplyText));
    partial void OnSelectedCameraDeviceChanged(CameraDeviceInfo? value)
    {
        if (!_isInitializing && value != null)
        {
            _ = ProbeCameraHardwareAsync();
        }
    }

    partial void OnWizardUseDedicatedGpuChanged(bool value) => RefreshWizardSummary();
    partial void OnWizardPowerProfileChanged(PowerDischargeProfile value) => RefreshWizardSummary();

    partial void OnConfidenceThresholdChanged(float value) => ReprocessCurrentStaticFrameIfAny();
    partial void OnIouThresholdChanged(float value) => ReprocessCurrentStaticFrameIfAny();
    partial void OnShowFireChanged(bool value) => ReprocessCurrentStaticFrameIfAny();
    partial void OnShowSmokeChanged(bool value) => ReprocessCurrentStaticFrameIfAny();
    partial void OnShowLightChanged(bool value) => ReprocessCurrentStaticFrameIfAny();
    partial void OnShowNonFireChanged(bool value) => ReprocessCurrentStaticFrameIfAny();

    // ==================== NAVIGATION COMMANDS ====================

    [RelayCommand] private void NavigateLiveMonitor() => ActiveWorkspace = WorkspaceView.LiveMonitor;
    [RelayCommand] private void NavigateCameras() => ActiveWorkspace = WorkspaceView.Cameras;
    [RelayCommand] private void NavigateTelemetry() => ActiveWorkspace = WorkspaceView.Telemetry;
    [RelayCommand] private void NavigateHardware() => ActiveWorkspace = WorkspaceView.Hardware;
    [RelayCommand] private void NavigateSettings() => ActiveWorkspace = WorkspaceView.Settings;

    // ==================== THEME & INPUT SIZE COMMANDS ====================

    [RelayCommand] private void SetThemeAuto() => SelectedTheme = PlatformTheme.Auto;
    [RelayCommand] private void SetThemeNvidia() => SelectedTheme = PlatformTheme.NvidiaGreen;
    [RelayCommand] private void SetThemeAmd() => SelectedTheme = PlatformTheme.AmdRed;
    [RelayCommand] private void SetThemeIntel() => SelectedTheme = PlatformTheme.IntelBlue;

    [RelayCommand] private void SetInputSize320() => SelectedInputSize = 320;
    [RelayCommand] private void SetInputSize480() => SelectedInputSize = 480;
    [RelayCommand] private void SetInputSize640() => SelectedInputSize = 640;

    // ==================== FIRST-RUN WIZARD COMMANDS ====================

    [RelayCommand] private void SetWizardDedicatedGpuYes() => WizardUseDedicatedGpu = true;
    [RelayCommand] private void SetWizardDedicatedGpuNo() => WizardUseDedicatedGpu = false;
    [RelayCommand] private void SetWizardPowerAc() => WizardPowerProfile = PowerDischargeProfile.AcPerformance;
    [RelayCommand] private void SetWizardPowerBalanced() => WizardPowerProfile = PowerDischargeProfile.BalancedHybrid;
    [RelayCommand] private void SetWizardPowerBattery() => WizardPowerProfile = PowerDischargeProfile.BatteryEco;

    [RelayCommand]
    private async Task ReScanHardwareAsync()
    {
        StatusMessage = "Re-scanning host CPU, GPU, drivers, and runtimes...";
        var detected = await Task.Run(() => HardwareDetector.Detect());
        Hardware = detected;
        RefreshWizardSummary();
        RefreshBackendBadges();
        UpdateAllComputedLabels();
        StatusMessage = $"Hardware scan complete ({Hardware.ProbeElapsedMs} ms): {Hardware.GpuName}";
    }

    [RelayCommand]
    private async Task SaveWizardAndLaunchAsync()
    {
        _settings.ApplyRecommendedHardwarePreset(Hardware, WizardUseDedicatedGpu, WizardPowerProfile);
        _settings.FirstRunComplete = true;
        _settings.Save(_configOverridePath);

        _isInitializing = true;
        LoadSettingsIntoViewModel(_settings);
        _isInitializing = false;

        ShowFirstRunWizard = false;
        ActiveWorkspace = WorkspaceView.LiveMonitor;
        UpdateAllComputedLabels();
        ApplyThemeSelection(SelectedTheme);

        await ReloadEngineAsync(persistSettings: true);
        StatusMessage = $"First-run calibration saved to {ConfigPathDisplay}";
    }

    [RelayCommand]
    private void ReRunFirstRunWizard()
    {
        WizardUseDedicatedGpu = UseDedicatedGpu;
        WizardPowerProfile = SelectedPowerProfile;
        RefreshWizardSummary();
        ShowFirstRunWizard = true;
    }

    private void RefreshWizardSummary()
    {
        var preview = new AppSettings
        {
            SelectedCameraWidth = SelectedCameraWidth,
            SelectedCameraHeight = SelectedCameraHeight
        };
        preview.ApplyRecommendedHardwarePreset(Hardware, WizardUseDedicatedGpu, WizardPowerProfile);

        bool dgpuActive = WizardUseDedicatedGpu && Hardware.HasDedicatedGpu;
        WizardSummaryBackend = preview.PreferredBackend switch
        {
            BackendType.TensorRt => "NVIDIA TensorRT / CUDA (FP16)",
            BackendType.DirectML => "ONNX DirectML (DX12 GPU)",
            BackendType.OpenVino => $"OpenVINO IR Runtime ({preview.OpenVinoDevice})",
            BackendType.Cpu => "ONNX Runtime — CPU Multi-Thread",
            _ => "Auto-Selected Best Backend"
        };

        WizardSummaryDevice = dgpuActive
            ? $"{ShortGpuName(Hardware.GpuName)} (dGPU Active)"
            : (!string.IsNullOrWhiteSpace(Hardware.IntegratedGpuName)
                ? $"{Hardware.IntegratedGpuName} / CPU"
                : $"{ShortCpuName(Hardware.CpuName)} (CPU Only)");

        WizardSummaryTensor = $"{SelectedInputSize} × {SelectedInputSize} · FP32/FP16 Auto";
        WizardSummaryFpsCeiling = preview.TargetFpsCeiling <= 0
            ? "UNLIMITED (>=30 FPS Nominal)"
            : $"{preview.TargetFpsCeiling} FPS CAP ({(preview.TargetFpsCeiling >= 30 ? "Balanced" : "Battery Eco")})";

        var resolvedTheme = SelectedTheme == PlatformTheme.Auto
            ? ThemeManager.ResolveForBackend(preview.PreferredBackend, Hardware)
            : SelectedTheme;
        WizardSummaryTheme = resolvedTheme switch
        {
            PlatformTheme.NvidiaGreen => "NVIDIA GREEN (#76B900) Auto",
            PlatformTheme.AmdRed => "AMD RED (#ED1C24) Auto",
            PlatformTheme.IntelBlue => "INTEL BLUE (#0071C5) Auto",
            _ => "AUTO-DETECT"
        };
        WizardSummaryPersistence = "config.json (firstRunComplete: true)";
    }

    // ==================== SETTINGS COMMANDS ====================

    [RelayCommand] private void SetDedicatedGpuYes() => UseDedicatedGpu = true;
    [RelayCommand] private void SetDedicatedGpuNo() => UseDedicatedGpu = false;

    [RelayCommand] private void SelectBackendDirectMl() => SelectedBackend = BackendType.DirectML;
    [RelayCommand] private void SelectBackendTensorRt() => SelectedBackend = BackendType.TensorRt;
    [RelayCommand] private void SelectBackendOpenVino() => SelectedBackend = BackendType.OpenVino;
    [RelayCommand] private void SelectBackendCpu() => SelectedBackend = BackendType.Cpu;

    [RelayCommand]
    private async Task SwitchBackendAndReloadAsync(string backendName)
    {
        SelectedBackend = backendName.ToLowerInvariant() switch
        {
            "directml" => BackendType.DirectML,
            "tensorrt" => BackendType.TensorRt,
            "openvino" => BackendType.OpenVino,
            "cpu" => BackendType.Cpu,
            _ => BackendType.Auto
        };
        if (SelectedBackend is BackendType.DirectML or BackendType.TensorRt)
        {
            UseDedicatedGpu = true;
        }
        await ReloadEngineAsync(persistSettings: true);
    }

    [RelayCommand] private void SetPowerAc() => SelectedPowerProfile = PowerDischargeProfile.AcPerformance;
    [RelayCommand] private void SetPowerBalanced() => SelectedPowerProfile = PowerDischargeProfile.BalancedHybrid;
    [RelayCommand] private void SetPowerBattery() => SelectedPowerProfile = PowerDischargeProfile.BatteryEco;

    [RelayCommand] private void SetFpsCeiling0() => TargetFpsCeiling = 0;
    [RelayCommand] private void SetFpsCeiling60() => TargetFpsCeiling = 60;
    [RelayCommand] private void SetFpsCeiling30() => TargetFpsCeiling = 30;
    [RelayCommand] private void SetFpsCeiling15() => TargetFpsCeiling = 15;

    [RelayCommand]
    private void DecrementCpuThreads()
    {
        int current = CpuWorkerThreads <= 0 ? Hardware.CpuThreadCount : CpuWorkerThreads;
        CpuWorkerThreads = Math.Max(1, current - 1);
    }

    [RelayCommand]
    private void IncrementCpuThreads()
    {
        int maxThreads = Math.Max(1, Hardware.CpuThreadCount);
        if (CpuWorkerThreads <= 0)
        {
            CpuWorkerThreads = maxThreads;
            return;
        }
        int next = CpuWorkerThreads + 1;
        CpuWorkerThreads = next >= maxThreads ? 0 : next; // Wrap to Auto (0) at max
    }

    [RelayCommand]
    private async Task ResetDefaultsAsync()
    {
        _settings.ResetToDefaults(Hardware);
        _settings.FirstRunComplete = true;
        _settings.Save(_configOverridePath);

        _isInitializing = true;
        LoadSettingsIntoViewModel(_settings);
        _isInitializing = false;

        ApplyThemeSelection(SelectedTheme);
        UpdateAllComputedLabels();
        await ReloadEngineAsync(persistSettings: true);
        StatusMessage = "Factory defaults restored and engine reloaded.";
    }

    [RelayCommand]
    private void BrowseSnapshotDirectory()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select Snapshot Capture Directory"
        };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
        {
            SnapshotDirectory = dlg.FolderName;
            PersistSettings();
        }
    }

    // ==================== CAMERA PROBE & RESOLUTION MATRIX ====================

    [RelayCommand]
    public async Task ProbeCameraHardwareAsync()
    {
        if (IsProbingCamera) return;
        IsProbingCamera = true;
        StatusMessage = "Probing camera hardware capability pins (4K UHD -> 320×240)...";

        bool resumeWebcamAfterProbe = IsStreaming && ActiveSourceTab == "WEBCAM" && !_simulateCameraProbe;
        if (resumeWebcamAfterProbe)
        {
            // Release exclusive DShow/MSMF capture handle so live hardware probing succeeds
            StopStreaming();
        }

        try
        {
            if (CameraDevices.Count == 0)
                RefreshCameraDeviceList();

            int camIdx = SelectedCameraDevice?.Index ?? _settings.SelectedCameraIndex;
            double baseline = _baseline640Fps > 5.0 ? _baseline640Fps : 48.2;
            bool sim = _simulateCameraProbe;
            int activeW = SelectedCameraWidth;
            int activeH = SelectedCameraHeight;

            var modes = await Task.Run(() =>
                CameraCapabilityProber.ProbeDeviceModes(camIdx, baseline, sim, activeW, activeH));

            ResolutionModes.Clear();
            foreach (var m in modes)
                ResolutionModes.Add(m);

            SupportedModesCount = ResolutionModes.Count(m => m.IsSupported);
            UnsupportedModesCount = ResolutionModes.Count(m => !m.IsSupported);

            var active = ResolutionModes.FirstOrDefault(m => m.IsActive && m.IsSupported)
                         ?? ResolutionModes.FirstOrDefault(m => m.IsSupported);
            if (active != null)
            {
                foreach (var m in ResolutionModes) m.IsActive = ReferenceEquals(m, active);
                SelectedResolutionMode = active;
                SelectedCameraWidth = active.Width;
                SelectedCameraHeight = active.Height;
            }
            else
            {
                SelectedResolutionMode = null;
            }

            UpdateNegotiatedDiagnostics();
            OnPropertyChanged(nameof(ProbeModesTotalText));
            OnPropertyChanged(nameof(ProbeSupportedText));
            OnPropertyChanged(nameof(ProbeUnsupportedText));

            if (CompactFpsHistory.Count == 0)
                SeedCameraTransitionCurve();

            StatusMessage = $"Camera probe complete: {SupportedModesCount}/{ResolutionModes.Count} resolutions supported.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Camera probe error: {ex.Message}";
        }
        finally
        {
            IsProbingCamera = false;
            if (resumeWebcamAfterProbe)
            {
                try
                {
                    int idx = SelectedCameraDevice?.Index ?? _settings.SelectedCameraIndex;
                    _source.TargetFpsCeiling = TargetFpsCeiling;
                    await Task.Run(() => _source.StartWebcam(idx, SelectedCameraWidth, SelectedCameraHeight));
                    SourceBadgeText = _source.ActiveSourceLabel;
                    StartLoop();
                }
                catch
                {
                    // Best-effort stream resume after hardware re-probe
                }
            }
        }
    }

    [RelayCommand]
    private void SelectResolutionMode(CameraResolutionMode? mode)
    {
        if (mode == null || !mode.IsSupported) return;

        foreach (var m in ResolutionModes)
            m.IsActive = ReferenceEquals(m, mode);

        SelectedResolutionMode = mode;
        SelectedCameraWidth = mode.Width;
        SelectedCameraHeight = mode.Height;
        UpdateNegotiatedDiagnostics();
        SeedCameraTransitionCurve();
        StatusMessage = $"Selected capture mode: {mode.Width}×{mode.Height} ({mode.Tier}) · Est. {mode.EstimatedYoloFpsText}";
    }

    [RelayCommand]
    private async Task ApplyResolutionToLiveMonitorAsync()
    {
        if (SelectedResolutionMode != null && !SelectedResolutionMode.IsSupported)
            return;

        PersistSettings();
        ActiveWorkspace = WorkspaceView.LiveMonitor;

        if (IsStreaming && ActiveSourceTab == "WEBCAM")
        {
            await StartWebcamAsync();
        }
        else
        {
            StatusMessage = $"Applied {SelectedCameraWidth}×{SelectedCameraHeight} target resolution for Live Monitor.";
        }
    }

    private void UpdateNegotiatedDiagnostics()
    {
        var mode = SelectedResolutionMode;
        if (mode != null && mode.IsSupported)
        {
            string api = SelectedCameraDevice?.CaptureApi ?? "DirectShow";
            NegotiatedApiText = $"{api} (Hardware Pin)";
            NegotiatedModeText = $"{mode.Width} × {mode.Height} @ {mode.MaxCameraFps:0.0} Hz";
            NegotiatedFormatText = mode.PixelFormat.Equals("MJPG", StringComparison.OrdinalIgnoreCase)
                ? "MJPG (Compressed)"
                : $"{mode.PixelFormat} (Uncompressed)";
            NegotiatedBandwidthText = mode.EstimatedBandwidthText;
            double scale = mode.ComputeLetterboxScale(SelectedInputSize);
            NegotiatedLetterboxText = $"{SelectedInputSize} × {SelectedInputSize} ({scale:0.00}x Scale)";
        }
        else
        {
            NegotiatedApiText = IsProbingCamera ? "Probing..." : (SelectedCameraDevice?.CaptureApi ?? "No Device");
            NegotiatedModeText = IsProbingCamera ? "Probing..." : "No Active Mode";
            NegotiatedFormatText = "—";
            NegotiatedBandwidthText = "—";
            NegotiatedLetterboxText = "—";
        }
    }

    private void SeedCameraTransitionCurve()
    {
        double target = SelectedResolutionMode?.EstimatedYoloFps ?? _baseline640Fps;
        if (target < 10.0) target = 42.0;

        CompactFpsHistory.Clear();
        double[] factors = { 0.07, 0.06, 0.08, 0.10, 0.25, 0.38, 0.50, 0.62, 0.78, 0.92, 0.99, 1.00 };
        foreach (var f in factors)
            CompactFpsHistory.Add(Math.Round(target * f, 1));
    }

    // ==================== ENGINE RELOAD & SOURCES ====================

    [RelayCommand]
    public async Task ReloadEngineAsync() => await ReloadEngineAsync(persistSettings: true);

    private async Task ReloadEngineAsync(bool persistSettings)
    {
        await _engineReloadLock.WaitAsync();
        IsBusy = true;
        StatusMessage = $"Loading {SelectedBackend} inference engine...";

        try
        {
            var req = SelectedBackend;
            var onnx = OnnxModelPath;
            var ov = OpenVinoModelPath;
            var trt = TensorRtModelPath;
            var sz = SelectedInputSize;
            var ovDev = SelectedOpenVinoDevice;
            var useDgpu = UseDedicatedGpu;
            var threads = CpuWorkerThreads;

            await Task.Run(() => _engine.LoadEngine(req, Hardware, onnx, ov, trt, sz, ovDev, useDgpu, threads));

            ActiveBackendName = _engine.ActiveDisplayName;
            ActiveBackendShort = _engine.ActiveBackendType switch
            {
                BackendType.DirectML => "DIRECTML",
                BackendType.TensorRt => "TENSORRT",
                BackendType.OpenVino => "OPENVINO",
                BackendType.Cpu => "CPU x64",
                _ => "AUTO"
            };
            ActiveDeviceName = _engine.ActiveDeviceName;
            ActiveDeviceShort = ShortDeviceTag(_engine.ActiveBackendType);
            StatusMessage = _engine.LastStatusMessage;
            RefreshBackendBadges();
            ApplyThemeSelection(SelectedTheme);
            UpdateAllComputedLabels();

            if (persistSettings)
                PersistSettings();

            ReprocessCurrentStaticFrameIfAny();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Engine Error: {ex.Message}";
            ActiveBackendName = "Error";
            ActiveBackendShort = "ERROR";
        }
        finally
        {
            IsBusy = false;
            _engineReloadLock.Release();
        }
    }

    [RelayCommand]
    private async Task ToggleStreamAsync()
    {
        if (IsStreaming)
        {
            StopStreaming();
        }
        else
        {
            await StartWebcamAsync();
        }
    }

    [RelayCommand]
    private async Task StartWebcamAsync()
    {
        StopStreaming();
        ShowRtspInputBar = false;
        ActiveSourceTab = "WEBCAM";
        ActiveWorkspace = WorkspaceView.LiveMonitor;

        int idx = SelectedCameraDevice?.Index ?? _settings.SelectedCameraIndex;
        int w = SelectedCameraWidth;
        int h = SelectedCameraHeight;
        try
        {
            StatusMessage = $"Opening webcam {idx} at {w}×{h}...";
            _source.TargetFpsCeiling = TargetFpsCeiling;
            await Task.Run(() => _source.StartWebcam(idx, w, h));
            SourceBadgeText = _source.ActiveSourceLabel;
            SourceShortName = $"CAM-{idx + 1:00}";
            NegotiatedApiText = $"{_source.CaptureApiName} (Active)";
            NegotiatedModeText = $"{_source.NegotiatedWidth} × {_source.NegotiatedHeight} @ {_source.NegotiatedFps:0.0} Hz";
            NegotiatedFormatText = _source.NegotiatedFourCc;
            StartLoop();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Webcam Error: {ex.Message}";
            MessageBox.Show(ex.Message, "Webcam Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private async Task OpenVideoAsync()
    {
        ShowRtspInputBar = false;
        var dlg = new OpenFileDialog
        {
            Title = "Select Video File",
            Filter = "Video Files|*.mp4;*.avi;*.mkv;*.mov;*.wmv|All Files|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        StopStreaming();
        ActiveSourceTab = "VIDEO";
        ActiveWorkspace = WorkspaceView.LiveMonitor;
        try
        {
            _source.TargetFpsCeiling = TargetFpsCeiling;
            await Task.Run(() => _source.OpenVideoFile(dlg.FileName));
            SourceBadgeText = _source.ActiveSourceLabel;
            SourceShortName = "VIDEO";
            StartLoop();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Video Error: {ex.Message}";
            MessageBox.Show(ex.Message, "Video Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private async Task OpenImageAsync()
    {
        ShowRtspInputBar = false;
        var dlg = new OpenFileDialog
        {
            Title = "Select Image File",
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All Files|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        ActiveSourceTab = "IMAGE";
        ActiveWorkspace = WorkspaceView.LiveMonitor;
        await RunSingleImageAsync(dlg.FileName, seedThroughputCurve: true);
    }

    [RelayCommand]
    private void ToggleRtspInputBar()
    {
        ActiveSourceTab = "RTSP";
        ShowRtspInputBar = !ShowRtspInputBar;
    }

    [RelayCommand]
    private async Task ConnectRtspAsync()
    {
        StopStreaming();
        ActiveSourceTab = "RTSP";
        ActiveWorkspace = WorkspaceView.LiveMonitor;
        try
        {
            StatusMessage = "Connecting to RTSP stream...";
            _source.TargetFpsCeiling = TargetFpsCeiling;
            await Task.Run(() => _source.OpenRtsp(RtspUrl));
            SourceBadgeText = _source.ActiveSourceLabel;
            SourceShortName = "RTSP-01";
            ShowRtspInputBar = false;
            PersistSettings();
            StartLoop();
        }
        catch (Exception ex)
        {
            StatusMessage = $"RTSP Error: {ex.Message}";
            MessageBox.Show(ex.Message, "RTSP Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    public void StopStreaming()
    {
        try
        {
            _loopCts?.Cancel();
            _loopTask?.Wait(1000);
        }
        catch
        {
            // Ignore cancellation timeout
        }
        finally
        {
            _loopCts?.Dispose();
            _loopCts = null;
            _loopTask = null;
            _source.Close();
            IsStreaming = false;
            if (!HasFrame)
                SourceBadgeText = "IDLE  //  NO ACTIVE SOURCE";
        }
    }

    [RelayCommand]
    public void TakeSnapshot()
    {
        lock (_frameLock)
        {
            if (_lastAnnotatedFrame == null || _lastAnnotatedFrame.Empty())
            {
                StatusMessage = "No active frame to snapshot.";
                return;
            }
            var dir = _settings.GetResolvedSnapshotDirectory();
            var path = OverlayRenderer.SaveSnapshot(_lastAnnotatedFrame, "manual", dir);
            StatusMessage = $"Snapshot saved: {Path.GetFileName(path)}";
            AddLogEntry(SourceShortName, "snapshot", 2, 1.0f, "-", ActiveBackendName, $"Saved {Path.GetFileName(path)}", path);
        }
    }

    [RelayCommand]
    private void BrowseOnnxModel()
    {
        var dlg = new OpenFileDialog { Title = "Select ONNX Model (.onnx)", Filter = "ONNX Models|*.onnx|All Files|*.*" };
        if (dlg.ShowDialog() == true)
        {
            OnnxModelPath = dlg.FileName;
            PersistSettings();
        }
    }

    [RelayCommand]
    private void BrowseOpenVinoModel()
    {
        var dlg = new OpenFileDialog { Title = "Select OpenVINO IR Model (.xml)", Filter = "OpenVINO IR XML|*.xml|All Files|*.*" };
        if (dlg.ShowDialog() == true)
        {
            OpenVinoModelPath = dlg.FileName;
            PersistSettings();
        }
    }

    [RelayCommand]
    private void BrowseTensorRtModel()
    {
        var dlg = new OpenFileDialog { Title = "Select TensorRT Engine (.engine / .plan)", Filter = "TensorRT Engines|*.engine;*.plan|All Files|*.*" };
        if (dlg.ShowDialog() == true)
        {
            TensorRtModelPath = dlg.FileName;
            PersistSettings();
        }
    }

    [RelayCommand]
    private void OpenScreenshotsFolder()
    {
        var dir = _settings.GetResolvedSnapshotDirectory();
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    [RelayCommand]
    private void ExportLogsCsv()
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export Detection Logs to CSV",
            Filter = "CSV Files|*.csv",
            FileName = $"fireguard_logs_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };
        if (dlg.ShowDialog() != true) return;

        var lines = new List<string> { "Timestamp,Source,Class,Confidence,Coordinates,Backend,Notes,SnapshotPath" };
        foreach (var e in EventLogs)
        {
            lines.Add($"\"{e.DateTimeText}\",\"{e.Source}\",\"{e.ClassName}\",\"{e.Confidence:0.000}\",\"{e.Coordinates}\",\"{e.Backend}\",\"{e.Notes}\",\"{e.SnapshotPath}\"");
        }
        File.WriteAllLines(dlg.FileName, lines);
        StatusMessage = $"Exported {EventLogs.Count} events to {Path.GetFileName(dlg.FileName)}";
    }

    [RelayCommand]
    private void ClearLogs()
    {
        EventLogs.Clear();
        RecentLogs.Clear();
        StatusMessage = "Event log history cleared.";
    }

    // ==================== INFERENCE EXECUTION ====================

    public async Task RunSingleImageAsync(string imagePath, bool seedThroughputCurve = false)
    {
        StopStreaming();
        try
        {
            var raw = _source.OpenImage(imagePath);
            SourceBadgeText = _source.ActiveSourceLabel;
            SourceShortName = "IMG-01";
            ActiveSourceTab = "IMAGE";
            lock (_frameLock)
            {
                _lastRawFrame?.Dispose();
                _lastRawFrame = raw;
            }

            if (seedThroughputCurve && _engine.IsLoaded)
            {
                // Run real warmup + measured inference samples so the external FpsLineChart plots genuine measured FPS
                int sampleRuns = _engine.ActiveBackendType == BackendType.Cpu ? 6 : 14;
                await Task.Run(() =>
                {
                    var enabled = GetEnabledClassSet();
                    var measuredFps = new List<double>(sampleRuns);
                    BackendOutput? lastOut = null;

                    for (int i = 0; i < sampleRuns; i++)
                    {
                        var o = _engine.Detect(raw, ConfidenceThreshold, IouThreshold, enabled);
                        lastOut = o;
                        double totMs = Math.Max(0.5, o.PreprocessMs + o.InferenceMs + o.PostprocessMs);
                        double fps = Math.Round(1000.0 / totMs, 1);
                        measuredFps.Add(fps);
                    }

                    if (lastOut != null)
                    {
                        double steadyFps = measuredFps.Count > 2 ? measuredFps.Skip(1).Average() : measuredFps[^1];
                        _baseline640Fps = steadyFps;
                        PublishFrameResult(raw, lastOut, isLiveStream: false, forceLog: true, batchMeasuredFps: measuredFps);
                    }
                });
            }
            else
            {
                await Task.Run(() => ProcessAndPublishFrame(raw, isLiveStream: false, forceLog: true));
            }

            StatusMessage = $"Analyzed {Path.GetFileName(imagePath)} via {ActiveBackendName} ({InferenceMsText})";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Image Error: {ex.Message}";
        }
    }

    public async Task RunBenchmarkAsync(string imagePath, int iterations, string? benchOutPath = null)
    {
        try
        {
            using var raw = Cv2.ImRead(imagePath, ImreadModes.Color);
            if (raw.Empty()) return;

            var enabled = GetEnabledClassSet();
            var res = await Task.Run(() => _engine.Benchmark(raw, iterations, ConfidenceThreshold, IouThreshold, enabled));

            _baseline640Fps = res.FullPipelineFps;
            CurrentFpsValue = Math.Round(res.FullPipelineFps, 1);
            FpsText = $"{res.FullPipelineFps:0.0}";
            InferenceMsText = $"{res.AvgInfMs:0.0} ms";
            LatencyShortText = $"{res.AvgInfMs:0.0}ms";
            PipelineMsText = $"Pre: {res.AvgPreMs:0.0} | Post: {res.AvgPostMs:0.0} ms";
            RecordFpsSample(res.FullPipelineFps);
            OnPropertyChanged(nameof(DirectMlSubtitle));

            string detSummary = string.Join(", ", res.LastDetections.Select(d => $"{d.ClassName}:{d.Confidence * 100f:0.0}%"));
            string line = $"BACKEND={ActiveBackendName} | ENGINE_STATUS={_engine.LastStatusMessage} | MODEL={Path.GetFileName(imagePath)} | ITERS={iterations} | " +
                          $"GPU_INF_MS={res.AvgInfMs:0.00} | GPU_FPS={res.PureGpuFps:0.0} | " +
                          $"PRE_MS={res.AvgPreMs:0.00} | POST_MS={res.AvgPostMs:0.00} | TOTAL_MS={res.AvgTotalMs:0.00} | PIPE_FPS={res.FullPipelineFps:0.0} | " +
                          $"DETS={res.LastDetections.Count} [{detSummary}]";
            StatusMessage = $"Bench ({iterations}×): GPU {res.PureGpuFps:0.0} FPS ({res.AvgInfMs:0.0} ms) | Full {res.FullPipelineFps:0.0} FPS ({res.AvgTotalMs:0.0} ms) via {ActiveBackendName}";

            if (!string.IsNullOrWhiteSpace(benchOutPath))
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(benchOutPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(benchOutPath, line + Environment.NewLine);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Benchmark Error: {ex.Message}";
            if (!string.IsNullOrWhiteSpace(benchOutPath))
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(benchOutPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(benchOutPath, $"ERROR={ex.Message}{Environment.NewLine}");
            }
        }
    }

    private void ReprocessCurrentStaticFrameIfAny()
    {
        if (IsStreaming || _isInitializing) return;
        Mat? clone = null;
        lock (_frameLock)
        {
            if (_lastRawFrame != null && !_lastRawFrame.Empty())
                clone = _lastRawFrame.Clone();
        }
        if (clone != null && _engine.IsLoaded)
        {
            try
            {
                ProcessAndPublishFrame(clone, isLiveStream: false, forceLog: false);
            }
            finally
            {
                clone.Dispose();
            }
        }
    }

    private void StartLoop()
    {
        _loopCts = new CancellationTokenSource();
        var token = _loopCts.Token;
        IsStreaming = true;
        StatusMessage = $"Live detection running via {ActiveBackendName}";

        _loopTask = Task.Run(() =>
        {
            var swFrame = Stopwatch.StartNew();
            var fpsWindow = new Queue<double>(30);

            while (!token.IsCancellationRequested)
            {
                if (!_source.TryReadFrame(out var frame) || frame == null)
                {
                    Thread.Sleep(5);
                    continue;
                }

                try
                {
                    swFrame.Restart();
                    ProcessAndPublishFrame(frame, isLiveStream: true, forceLog: false, fpsWindow);
                    double elapsedMs = swFrame.Elapsed.TotalMilliseconds;
                    if (elapsedMs < 1.0) Thread.Sleep(1);
                }
                catch (Exception ex)
                {
                    Application.Current?.Dispatcher.BeginInvoke(() => StatusMessage = $"Frame Error: {ex.Message}");
                }
                finally
                {
                    frame.Dispose();
                }
            }
        }, token);
    }

    private HashSet<int> GetEnabledClassSet()
    {
        var enabled = new HashSet<int>();
        if (ShowFire) enabled.Add(0);
        if (ShowLight) enabled.Add(1);
        if (ShowNonFire) enabled.Add(2);
        if (ShowSmoke) enabled.Add(3);
        return enabled;
    }

    private void ProcessAndPublishFrame(Mat rawFrame, bool isLiveStream, bool forceLog, Queue<double>? fpsWindow = null)
    {
        if (!_engine.IsLoaded) return;
        var output = _engine.Detect(rawFrame, ConfidenceThreshold, IouThreshold, GetEnabledClassSet());
        PublishFrameResult(rawFrame, output, isLiveStream, forceLog, fpsWindow: fpsWindow);
    }

    private void PublishFrameResult(
        Mat rawFrame,
        BackendOutput output,
        bool isLiveStream,
        bool forceLog,
        Queue<double>? fpsWindow = null,
        List<double>? batchMeasuredFps = null)
    {
        // Strictly clean camera viewport: OverlayRenderer draws ONLY sharp 0px bounding boxes
        using var annotated = OverlayRenderer.DrawDetections(rawFrame, output.Detections);

        lock (_frameLock)
        {
            _lastAnnotatedFrame?.Dispose();
            _lastAnnotatedFrame = annotated.Clone();
        }

        BitmapSource bmp = annotated.ToBitmapSource();
        bmp.Freeze();

        int fireC = output.Detections.Count(d => d.ClassId == 0);
        int lightC = output.Detections.Count(d => d.ClassId == 1);
        int nonFireC = output.Detections.Count(d => d.ClassId == 2);
        int smokeC = output.Detections.Count(d => d.ClassId == 3);
        float maxFireConf = output.Detections.Where(d => d.ClassId == 0).Select(d => d.Confidence).DefaultIfEmpty(0f).Max();
        float maxSmokeConf = output.Detections.Where(d => d.ClassId == 3).Select(d => d.Confidence).DefaultIfEmpty(0f).Max();

        double totalMs = Math.Max(0.5, output.PreprocessMs + output.InferenceMs + output.PostprocessMs);
        double instFps = 1000.0 / totalMs;
        double displayFps = instFps;
        if (fpsWindow != null)
        {
            fpsWindow.Enqueue(instFps);
            if (fpsWindow.Count > 30) fpsWindow.Dequeue();
            displayFps = fpsWindow.Average();
        }
        else if (batchMeasuredFps != null && batchMeasuredFps.Count > 0)
        {
            displayFps = batchMeasuredFps.Count > 1 ? batchMeasuredFps.Skip(1).Average() : batchMeasuredFps[^1];
        }

        string savedSnapshot = string.Empty;
        if (fireC > 0 && AutoSnapshotOnFire && isLiveStream && (DateTime.Now - _lastAutoSnapshot).TotalSeconds >= 5)
        {
            _lastAutoSnapshot = DateTime.Now;
            savedSnapshot = OverlayRenderer.SaveSnapshot(annotated, "fire_alert", _settings.GetResolvedSnapshotDirectory());
        }
        if (fireC > 0 && AlertSoundEnabled && isLiveStream && (DateTime.Now - _lastAlertChime).TotalSeconds >= 5)
        {
            _lastAlertChime = DateTime.Now;
            try { SystemSounds.Exclamation.Play(); } catch { }
        }

        Application.Current?.Dispatcher.Invoke(() =>
        {
            CurrentFrameImage = bmp;
            HasFrame = true;
            TotalFrames++;
            FireCount = fireC;
            SmokeCount = smokeC;
            LightCount = lightC;
            NonFireCount = nonFireC;
            MaxFireConfText = fireC > 0 ? $"CONF {maxFireConf * 100f:0}%" : "CLEAR";
            MaxSmokeConfText = smokeC > 0 ? $"CONF {maxSmokeConf * 100f:0}%" : "CLEAR";

            CurrentFpsValue = Math.Round(displayFps, 1);
            FpsText = $"{displayFps:0.0}";
            InferenceMsText = $"{output.InferenceMs:0.0} ms";
            LatencyShortText = $"{output.InferenceMs:0.0}ms";
            PipelineMsText = $"Pre: {output.PreprocessMs:0.0} | Post: {output.PostprocessMs:0.0} ms";
            OnPropertyChanged(nameof(DirectMlSubtitle));

            if (batchMeasuredFps != null && batchMeasuredFps.Count > 0)
            {
                FpsHistory.Clear();
                foreach (var sample in batchMeasuredFps)
                    FpsHistory.Add(sample);
                UpdateFpsStatsFromHistory();
            }
            else
            {
                RecordFpsSample(Math.Round(displayFps, 1));
            }

            IsFireAlertActive = fireC > 0;
            if (fireC > 0)
            {
                FireAlertHeadline = "FIRE DETECTED";
                FireAlertSubtext = $"{fireC} FIRE · {smokeC} SMOKE · MAX {maxFireConf * 100f:0}%";
                CamerasStatusHeadline = "FIRE DETECTED";
                CamerasStatusDetail = $"{fireC} FIRE · {maxFireConf * 100f:0}%";
            }
            else if (smokeC > 0)
            {
                FireAlertHeadline = "NO FIRE — SMOKE MONITORED";
                FireAlertSubtext = $"0 FIRE · {smokeC} SMOKE · MAX {maxSmokeConf * 100f:0}%";
                CamerasStatusHeadline = "NO FIRE — SMOKE";
                CamerasStatusDetail = $"{smokeC} SMOKE · {maxSmokeConf * 100f:0}%";
            }
            else
            {
                FireAlertHeadline = "NO FIRE — SCENE CLEAR";
                FireAlertSubtext = "0 ALERTS";
                CamerasStatusHeadline = "NO FIRE — CLEAR";
                CamerasStatusDetail = "0 ALERTS";
            }

            if (forceLog || (output.Detections.Count > 0 && (DateTime.Now - _lastLogTime).TotalSeconds >= 1.2))
            {
                _lastLogTime = DateTime.Now;
                foreach (var det in output.Detections.OrderByDescending(d => d.Confidence).Take(6))
                {
                    string note = det.ClassId == 0 && !string.IsNullOrEmpty(savedSnapshot)
                        ? $"Auto-snapshot: {Path.GetFileName(savedSnapshot)}"
                        : det.ClassId == 0 ? "Active flame hazard detected"
                        : det.ClassId == 3 ? "Smoke plume tracked"
                        : det.ClassId == 1 ? "Bright light differentiated"
                        : "Non-fire background object";
                    AddLogEntry(SourceShortName, det.ClassName, det.ClassId, det.Confidence, det.BoxSummary, ActiveBackendName, note, det.ClassId == 0 ? savedSnapshot : string.Empty);
                }
            }
        });
    }

    private void RecordFpsSample(double fps)
    {
        if (double.IsNaN(fps) || double.IsInfinity(fps)) return;
        FpsHistory.Add(Math.Round(Math.Max(0, fps), 1));
        while (FpsHistory.Count > 60)
            FpsHistory.RemoveAt(0);
        UpdateFpsStatsFromHistory();
    }

    private void UpdateFpsStatsFromHistory()
    {
        if (FpsHistory.Count == 0)
        {
            FpsMinText = "0.0";
            FpsAvgText = "0.0";
            FpsMaxText = "0.0";
            return;
        }
        FpsMinText = $"{FpsHistory.Min():0.0}";
        FpsAvgText = $"{FpsHistory.Average():0.0}";
        FpsMaxText = $"{FpsHistory.Max():0.0}";
    }

    private void AddLogEntry(string source, string className, int classId, float conf, string coords, string backend, string notes, string snapshot = "")
    {
        var entry = new DetectionLogEntry(DateTime.Now, source, className, classId, conf, coords, backend, notes, snapshot);
        EventLogs.Insert(0, entry);
        if (EventLogs.Count > 500) EventLogs.RemoveAt(EventLogs.Count - 1);

        RecentLogs.Insert(0, entry);
        while (RecentLogs.Count > 8) RecentLogs.RemoveAt(RecentLogs.Count - 1);
    }

    // ==================== THEME & BADGES ====================

    private void ApplyThemeSelection(PlatformTheme theme)
    {
        IsThemeAuto = theme == PlatformTheme.Auto;
        IsThemeNvidia = theme == PlatformTheme.NvidiaGreen;
        IsThemeAmd = theme == PlatformTheme.AmdRed;
        IsThemeIntel = theme == PlatformTheme.IntelBlue;

        var resolved = theme == PlatformTheme.Auto
            ? ThemeManager.ResolveForBackend(_engine.IsLoaded ? _engine.ActiveBackendType : Hardware.RecommendedBackend, Hardware)
            : theme;

        ThemeManager.ApplyAccent(resolved);
    }

    private void RefreshBackendBadges()
    {
        DirectMlBadge = _engine.ActiveBackendType == BackendType.DirectML ? "ACTIVE" : (UseDedicatedGpu ? "READY" : "dGPU OFF");
        OpenVinoBadge = _engine.ActiveBackendType == BackendType.OpenVino ? "ACTIVE" : (Hardware.HasOpenVino ? "READY" : "FALLBACK");
        TensorRtBadge = _engine.ActiveBackendType == BackendType.TensorRt
            ? "ACTIVE"
            : (!UseDedicatedGpu ? "dGPU OFF" : (Hardware.HasTensorRt ? "READY" : "OPTIONAL SDK"));
        CpuBadge = _engine.ActiveBackendType == BackendType.Cpu ? "ACTIVE" : "FALLBACK";
    }

    private void UpdateAllComputedLabels()
    {
        OnPropertyChanged(nameof(TopBreadcrumbText));
        OnPropertyChanged(nameof(TopBackendDeviceBadge));
        OnPropertyChanged(nameof(ActiveBackendKpiName));
        OnPropertyChanged(nameof(SidebarGpuTitle));
        OnPropertyChanged(nameof(SidebarCpuShort));
        OnPropertyChanged(nameof(SidebarProfileLine));
        OnPropertyChanged(nameof(SidebarPowerLine));
        OnPropertyChanged(nameof(PowerProfileShortName));
        OnPropertyChanged(nameof(ActiveResolutionApplyText));
        OnPropertyChanged(nameof(CpuThreadsDisplay));
        OnPropertyChanged(nameof(InputTensorSummary));
        OnPropertyChanged(nameof(ConfigPathDisplay));
        OnPropertyChanged(nameof(ConfigPersistenceLine));
        OnPropertyChanged(nameof(HardwareProbeMsText));
        OnPropertyChanged(nameof(HardwareCpuDetail));
        OnPropertyChanged(nameof(HardwareGpuDetail));
        OnPropertyChanged(nameof(HardwareRuntimesLine));
        OnPropertyChanged(nameof(HardwareRuntimesSubtext));
        OnPropertyChanged(nameof(DirectMlSubtitle));
        OnPropertyChanged(nameof(TensorRtSubtitle));
        OnPropertyChanged(nameof(OpenVinoSubtitle));
        OnPropertyChanged(nameof(CpuSubtitle));
        OnPropertyChanged(nameof(OnnxModelDisplayPath));
        OnPropertyChanged(nameof(OpenVinoModelDisplayPath));
        OnPropertyChanged(nameof(TensorRtModelDisplayPath));
        OnPropertyChanged(nameof(ProbeModesTotalText));
        OnPropertyChanged(nameof(ProbeSupportedText));
        OnPropertyChanged(nameof(ProbeUnsupportedText));
    }

    private string ShortDeviceTag(BackendType activeType)
    {
        if (activeType == BackendType.OpenVino) return $"OpenVINO {SelectedOpenVinoDevice}";
        if (activeType == BackendType.Cpu) return ShortCpuName(Hardware.CpuName);
        return ShortGpuName(Hardware.GpuName);
    }

    private static string ShortGpuName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "GPU";
        return name
            .Replace("NVIDIA GeForce ", "", StringComparison.OrdinalIgnoreCase)
            .Replace("AMD Radeon(TM) ", "Radeon ", StringComparison.OrdinalIgnoreCase)
            .Replace("AMD Radeon ", "Radeon ", StringComparison.OrdinalIgnoreCase)
            .Replace("Intel(R) ", "Intel ", StringComparison.OrdinalIgnoreCase)
            .Trim();
    }

    private static string ShortCpuName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "CPU";
        return name
            .Replace("4-Core Processor", "", StringComparison.OrdinalIgnoreCase)
            .Replace("6-Core Processor", "", StringComparison.OrdinalIgnoreCase)
            .Replace("8-Core Processor", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Processor", "", StringComparison.OrdinalIgnoreCase)
            .Trim();
    }

    public void PersistSettings()
    {
        _settings.UseDedicatedGpu = UseDedicatedGpu;
        _settings.PowerProfile = SelectedPowerProfile;
        _settings.TargetFpsCeiling = TargetFpsCeiling;
        _settings.CpuWorkerThreads = CpuWorkerThreads;
        _settings.AutoProbeWebcamOnStartup = AutoProbeWebcamOnStartup;
        _settings.PreferredBackend = SelectedBackend;
        _settings.AccentMode = SelectedTheme;
        _settings.ConfidenceThreshold = ConfidenceThreshold;
        _settings.IouThreshold = IouThreshold;
        _settings.InputSize = SelectedInputSize;
        _settings.OpenVinoDevice = SelectedOpenVinoDevice;
        _settings.EnableFp16Cache = EnableFp16Cache;
        _settings.ShowFire = ShowFire;
        _settings.ShowSmoke = ShowSmoke;
        _settings.ShowLight = ShowLight;
        _settings.ShowNonFire = ShowNonFire;
        _settings.AudibleHazardChime = AlertSoundEnabled;
        _settings.AutoSnapshotOnFire = AutoSnapshotOnFire;
        _settings.SnapshotDirectory = SnapshotDirectory;
        _settings.OnnxModelPath = OnnxModelPath;
        _settings.OpenVinoModelPath = OpenVinoModelPath;
        _settings.TensorRtModelPath = TensorRtModelPath;
        _settings.LastRtspUrl = RtspUrl;
        _settings.SelectedCameraIndex = SelectedCameraDevice?.Index ?? 0;
        _settings.SelectedCameraWidth = SelectedCameraWidth;
        _settings.SelectedCameraHeight = SelectedCameraHeight;
        _settings.ShowHudOverlay = false;
        _settings.Save(_configOverridePath);

        LastCalibratedText = FormatCalibratedTimestamp(_settings.LastCalibratedUtc);
        OnPropertyChanged(nameof(ConfigPersistenceLine));
    }

    private bool _isDisposed;

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        if (_settings.FirstRunComplete && !_isReadOnlyCliRun)
        {
            PersistSettings();
        }
        StopStreaming();
        lock (_frameLock)
        {
            _lastAnnotatedFrame?.Dispose();
            _lastRawFrame?.Dispose();
        }
        _source.Dispose();
        _engine.Dispose();
        _engineReloadLock.Dispose();
    }
}
