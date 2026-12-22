using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FireGuardAI.Core.Media;

public sealed class CameraDeviceInfo
{
    public int Index { get; init; }
    public string Name { get; init; } = string.Empty;
    public string CaptureApi { get; init; } = "DirectShow";
    public bool IsAvailable { get; init; }

    public string DisplayName => $"CAM-{Index + 1:00} · {Name} ({CaptureApi})";

    public override string ToString() => DisplayName;
}

public sealed partial class CameraResolutionMode : ObservableObject
{
    public int Width { get; init; }
    public int Height { get; init; }
    public string Tier { get; init; } = string.Empty;
    public string Aspect { get; init; } = string.Empty;
    public bool IsSupported { get; set; }
    public string PixelFormat { get; set; } = "—";
    public double MaxCameraFps { get; set; }
    public double EstimatedYoloFps { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    private bool _isActive;

    public string StatusLabel { get; set; } = "UNSUPPORTED BY DEVICE";

    public string DisplayResolution => $"{Width} × {Height}";
    public string MaxCameraFpsText => IsSupported && MaxCameraFps > 0 ? $"{MaxCameraFps:0} FPS" : "—";
    public string EstimatedYoloFpsText => IsSupported && EstimatedYoloFps > 0 ? $"{EstimatedYoloFps:0.0} FPS" : "—";
    public string ActionLabel => !IsSupported ? StatusLabel : (IsActive ? "ACTIVE" : "SELECT");

    public string EstimatedBandwidthText
    {
        get
        {
            if (!IsSupported || MaxCameraFps <= 0) return "—";
            double bytesPerPixel = PixelFormat.Equals("MJPG", StringComparison.OrdinalIgnoreCase) ? 0.27
                : PixelFormat.Equals("NV12", StringComparison.OrdinalIgnoreCase) || PixelFormat.Equals("I420", StringComparison.OrdinalIgnoreCase) ? 1.5
                : PixelFormat.Equals("RGB24", StringComparison.OrdinalIgnoreCase) ? 3.0
                : 2.0;
            double mbPerSec = (Width * Height * bytesPerPixel * MaxCameraFps) / (1024.0 * 1024.0);
            return $"{mbPerSec:0.0} MB/s";
        }
    }

    public double ComputeLetterboxScale(int inputSize = 640)
        => Width > 0 && Height > 0 ? Math.Min((double)inputSize / Width, (double)inputSize / Height) : 1.0;
}

public static class CameraCapabilityProber
{
    private const int ProbeTimeoutMs = 3000;

    public static readonly (int Width, int Height, string Tier, string Aspect)[] StandardResolutions =
    {
        (3840, 2160, "4K UHD", "16:9"),
        (2560, 1440, "QHD",    "16:9"),
        (1920, 1080, "FHD",    "16:9"),
        (1600, 900,  "HD+",    "16:9"),
        (1280, 720,  "HD",     "16:9"),
        (960,  540,  "qHD",    "16:9"),
        (800,  600,  "SVGA",   "4:3"),
        (640,  480,  "VGA",    "4:3"),
        (480,  360,  "nHD",    "4:3"),
        (320,  240,  "QVGA",   "4:3")
    };

    private readonly record struct NativePinMode(int Width, int Height, string PixelFormat, double MaxFps);
    private sealed record PinQueryResult(bool DeviceFound, List<NativePinMode> Modes);

    public static List<CameraDeviceInfo> EnumerateCameras(bool simulate1080pProbe = false)
    {
        if (simulate1080pProbe)
        {
            return new List<CameraDeviceInfo>
            {
                new()
                {
                    Index = 0,
                    Name = "Logitech C920 HD Pro",
                    CaptureApi = "DirectShow",
                    IsAvailable = true
                }
            };
        }

        var devices = RunBoundedSta(() => DirectShowCom.EnumerateVideoDevices(), ProbeTimeoutMs);
        if (devices != null && devices.Count > 0)
        {
            return devices;
        }

        return new List<CameraDeviceInfo>
        {
            new()
            {
                Index = 0,
                Name = "No Physical Camera Detected",
                CaptureApi = "DirectShow",
                IsAvailable = false
            }
        };
    }

    public static List<CameraResolutionMode> ProbeDeviceModes(
        int cameraIndex,
        double baseline640Fps,
        bool simulate1080pProbe = false,
        int activeWidth = 1280,
        int activeHeight = 720)
    {
        if (simulate1080pProbe)
        {
            return BuildSimulated1080pModes(baseline640Fps, activeWidth, activeHeight);
        }

        // Instant, non-blocking DirectShow COM IAMStreamConfig pin capability query (never opens video stream!)
        var probeResult = RunBoundedSta(
            () => DirectShowCom.QueryPinCapabilities(cameraIndex),
            ProbeTimeoutMs);

        if (probeResult == null || !probeResult.DeviceFound)
        {
            return BuildUnavailableModes("NO CAMERA DETECTED");
        }

        // Build lookup of best native capability per (Width, Height): highest FPS, preferring MJPG on tie
        var nativeMap = new Dictionary<(int W, int H), NativePinMode>();
        foreach (var cap in probeResult.Modes)
        {
            var key = (cap.Width, cap.Height);
            if (!nativeMap.TryGetValue(key, out var existing) || IsBetterMode(cap, existing))
            {
                nativeMap[key] = cap;
            }
        }

        var results = new List<CameraResolutionMode>(StandardResolutions.Length);
        foreach (var (targetW, targetH, tier, aspect) in StandardResolutions)
        {
            if (nativeMap.TryGetValue((targetW, targetH), out var bestCap))
            {
                results.Add(new CameraResolutionMode
                {
                    Width = targetW,
                    Height = targetH,
                    Tier = tier,
                    Aspect = aspect,
                    IsSupported = true,
                    PixelFormat = bestCap.PixelFormat,
                    MaxCameraFps = Math.Round(bestCap.MaxFps, 1),
                    EstimatedYoloFps = EstimateYoloFps(targetW, targetH, baseline640Fps),
                    IsActive = targetW == activeWidth && targetH == activeHeight,
                    StatusLabel = "SUPPORTED"
                });
            }
            else
            {
                results.Add(new CameraResolutionMode
                {
                    Width = targetW,
                    Height = targetH,
                    Tier = tier,
                    Aspect = aspect,
                    IsSupported = false,
                    PixelFormat = "—",
                    MaxCameraFps = 0,
                    EstimatedYoloFps = 0,
                    IsActive = false,
                    StatusLabel = "UNSUPPORTED BY DEVICE"
                });
            }
        }

        return results;
    }

    private static bool IsBetterMode(NativePinMode candidate, NativePinMode existing)
    {
        if (candidate.MaxFps > existing.MaxFps + 0.5) return true;
        if (existing.MaxFps > candidate.MaxFps + 0.5) return false;
        return FormatPriority(candidate.PixelFormat) > FormatPriority(existing.PixelFormat);
    }

    private static int FormatPriority(string fmt) => fmt.ToUpperInvariant() switch
    {
        "MJPG" => 100,
        "H264" => 90,
        "NV12" => 80,
        "YUY2" => 70,
        "I420" => 60,
        "RGB24" => 50,
        "RGB32" => 40,
        _ => 10
    };

    private static List<CameraResolutionMode> BuildUnavailableModes(string statusLabel)
    {
        var list = new List<CameraResolutionMode>(StandardResolutions.Length);
        foreach (var (w, h, tier, aspect) in StandardResolutions)
        {
            list.Add(new CameraResolutionMode
            {
                Width = w,
                Height = h,
                Tier = tier,
                Aspect = aspect,
                IsSupported = false,
                PixelFormat = "—",
                MaxCameraFps = 0,
                EstimatedYoloFps = 0,
                IsActive = false,
                StatusLabel = statusLabel
            });
        }
        return list;
    }

    private static List<CameraResolutionMode> BuildSimulated1080pModes(
        double baseline640Fps,
        int activeWidth,
        int activeHeight)
    {
        // Realistic Logitech C920 HD Pro 1080p profile (4K UHD & QHD unsupported by hardware)
        var specs = new (int W, int H, string Tier, string Aspect, bool Supported, string Fmt, double CamFps, double RefYoloFps)[]
        {
            (3840, 2160, "4K UHD", "16:9", false, "—",    0,  0.0),
            (2560, 1440, "QHD",    "16:9", false, "—",    0,  0.0),
            (1920, 1080, "FHD",    "16:9", true,  "MJPG", 30, 36.4),
            (1600, 900,  "HD+",    "16:9", true,  "MJPG", 30, 41.0),
            (1280, 720,  "HD",     "16:9", true,  "MJPG", 60, 48.2),
            (960,  540,  "qHD",    "16:9", true,  "MJPG", 60, 51.0),
            (800,  600,  "SVGA",   "4:3",  true,  "YUY2", 30, 52.4),
            (640,  480,  "VGA",    "4:3",  true,  "YUY2", 60, 54.8),
            (480,  360,  "nHD",    "4:3",  true,  "YUY2", 60, 56.0),
            (320,  240,  "QVGA",   "4:3",  true,  "YUY2", 60, 58.2)
        };

        bool useMeasuredBaseline = baseline640Fps > 5.0;
        var list = new List<CameraResolutionMode>(specs.Length);

        foreach (var s in specs)
        {
            double estYolo = s.Supported
                ? (useMeasuredBaseline ? EstimateYoloFps(s.W, s.H, baseline640Fps) : s.RefYoloFps)
                : 0.0;

            list.Add(new CameraResolutionMode
            {
                Width = s.W,
                Height = s.H,
                Tier = s.Tier,
                Aspect = s.Aspect,
                IsSupported = s.Supported,
                PixelFormat = s.Fmt,
                MaxCameraFps = s.CamFps,
                EstimatedYoloFps = Math.Round(estYolo, 1),
                IsActive = s.Supported && s.W == activeWidth && s.H == activeHeight,
                StatusLabel = s.Supported ? "SUPPORTED" : "UNSUPPORTED BY DEVICE"
            });
        }

        return list;
    }

    public static double EstimateYoloFps(int width, int height, double baseline640Fps)
    {
        double clampedBase = baseline640Fps > 1.0 ? baseline640Fps : 52.0;
        double baseFrameMs = 1000.0 / clampedBase;

        // Account for capture decode + resize overhead scaling smoothly with megapixels vs 640x480 (~0.31 MP)
        double megapixels = (width * (double)height) / 1_000_000.0;
        double deltaMp = megapixels - 0.3072;
        double resizeOverheadMs = deltaMp * 3.6;

        double estTotalMs = Math.Max(1.0, baseFrameMs + resizeOverheadMs);
        return Math.Round(1000.0 / estTotalMs, 1);
    }

    public static string DecodeFourCc(double fourCcValue)
        => DecodeFourCcInt((int)fourCcValue);

    private static string DecodeFourCcInt(int code)
    {
        if (code == 0) return "BGR3";

        var sb = new StringBuilder(4);
        for (int i = 0; i < 4; i++)
        {
            char c = (char)((code >> (i * 8)) & 0xFF);
            if (c >= 32 && c <= 126)
                sb.Append(c);
        }

        var result = sb.ToString().Trim();
        return result.Length >= 3 ? result.ToUpperInvariant() : "BGR3";
    }

    /// <summary>
    /// Runs a COM probe on an isolated background STA thread with a strict timeout so a buggy
    /// driver can never hang UI responsiveness or process exit.
    /// </summary>
    private static T? RunBoundedSta<T>(Func<T> action, int timeoutMs) where T : class
    {
        T? result = default;
        using var done = new ManualResetEventSlim(false);

        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch
            {
                result = default;
            }
            finally
            {
                done.Set();
            }
        })
        {
            IsBackground = true,
            Name = "FireGuard-DShowProbe"
        };

        try
        {
            thread.SetApartmentState(ApartmentState.STA);
        }
        catch
        {
            // Ignore if apartment state cannot be set.
        }

        thread.Start();
        return done.Wait(timeoutMs) ? result : default;
    }

    /// <summary>
    /// Pure C# COM interop for Windows DirectShow device enumeration and non-blocking
    /// IAMStreamConfig pin capability inspection (zero extra NuGet dependencies).
    /// </summary>
    private static class DirectShowCom
    {
        private static readonly Guid CLSID_SystemDeviceEnum = new("62BE5D10-60EB-11d0-BD3B-00A0C911CE86");
        private static readonly Guid CLSID_VideoInputDeviceCategory = new("860BB310-5D01-11d0-BD3B-00A0C911CE86");
        private static readonly Guid IID_IPropertyBag = new("55272A00-42CB-11CE-8135-00AA004BB851");
        private static readonly Guid IID_IBaseFilter = new("56a86895-0ad4-11ce-b03a-0020af0ba770");
        private static readonly Guid FORMAT_VideoInfo = new("05589f80-c356-11ce-bf01-00aa0055595a");
        private static readonly Guid FORMAT_VideoInfo2 = new("f72a76a0-eb0a-11d0-ace4-0000c0cc16ba");
        private static readonly Guid MEDIASUBTYPE_RGB24 = new("e436eb7d-524f-11ce-9f53-0020af0ba770");
        private static readonly Guid MEDIASUBTYPE_RGB32 = new("e436eb7e-524f-11ce-9f53-0020af0ba770");
        private static readonly Guid MEDIASUBTYPE_RGB565 = new("e436eb7b-524f-11ce-9f53-0020af0ba770");
        private static readonly byte[] FourCcGuidTail = { 0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71 };

        private const int PinDirOutput = 1;

        public static List<CameraDeviceInfo> EnumerateVideoDevices()
        {
            var devices = new List<CameraDeviceInfo>();
            object? devEnumObj = null;
            IEnumMoniker? enumMoniker = null;

            try
            {
                var comType = Type.GetTypeFromCLSID(CLSID_SystemDeviceEnum);
                if (comType == null) return devices;

                devEnumObj = Activator.CreateInstance(comType);
                if (devEnumObj is not ICreateDevEnum devEnum) return devices;

                Guid category = CLSID_VideoInputDeviceCategory;
                int hr = devEnum.CreateClassEnumerator(ref category, out enumMoniker, 0);
                if (hr != 0 || enumMoniker == null) return devices;

                var monikers = new IMoniker[1];
                int index = 0;

                while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0 && monikers[0] != null)
                {
                    IMoniker moniker = monikers[0];
                    monikers[0] = null!;
                    try
                    {
                        string name = ReadFriendlyName(moniker);
                        devices.Add(new CameraDeviceInfo
                        {
                            Index = index,
                            Name = string.IsNullOrWhiteSpace(name) ? $"USB Camera #{index + 1}" : name,
                            CaptureApi = "DirectShow",
                            IsAvailable = true
                        });
                        index++;
                    }
                    finally
                    {
                        SafeRelease(moniker);
                    }
                }
            }
            catch
            {
                // Return whatever devices were cleanly enumerated.
            }
            finally
            {
                SafeRelease(enumMoniker);
                SafeRelease(devEnumObj);
            }

            return devices;
        }

        public static PinQueryResult QueryPinCapabilities(int cameraIndex)
        {
            var modes = new List<NativePinMode>();
            if (cameraIndex < 0) return new PinQueryResult(false, modes);

            object? devEnumObj = null;
            IEnumMoniker? enumMoniker = null;
            IMoniker? targetMoniker = null;
            object? filterObj = null;
            IEnumPins? enumPins = null;

            try
            {
                var comType = Type.GetTypeFromCLSID(CLSID_SystemDeviceEnum);
                if (comType == null) return new PinQueryResult(false, modes);

                devEnumObj = Activator.CreateInstance(comType);
                if (devEnumObj is not ICreateDevEnum devEnum) return new PinQueryResult(false, modes);

                Guid category = CLSID_VideoInputDeviceCategory;
                int hr = devEnum.CreateClassEnumerator(ref category, out enumMoniker, 0);
                if (hr != 0 || enumMoniker == null) return new PinQueryResult(false, modes);

                var monikers = new IMoniker[1];
                int currentIdx = 0;
                while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0 && monikers[0] != null)
                {
                    if (currentIdx == cameraIndex)
                    {
                        targetMoniker = monikers[0];
                        monikers[0] = null!;
                        break;
                    }
                    SafeRelease(monikers[0]);
                    monikers[0] = null!;
                    currentIdx++;
                }

                if (targetMoniker == null) return new PinQueryResult(false, modes);

                Guid iidFilter = IID_IBaseFilter;
                targetMoniker.BindToObject(null!, null!, ref iidFilter, out filterObj);
                if (filterObj is not IBaseFilter baseFilter) return new PinQueryResult(false, modes);

                if (baseFilter.EnumPins(out enumPins) != 0 || enumPins == null)
                    return new PinQueryResult(true, modes);

                var pins = new IPin[1];
                while (enumPins.Next(1, pins, IntPtr.Zero) == 0 && pins[0] != null)
                {
                    IPin pin = pins[0];
                    pins[0] = null!;
                    try
                    {
                        if (pin.QueryDirection(out int dir) == 0 && dir != PinDirOutput)
                            continue;

                        if (pin is IAMStreamConfig streamConfig)
                        {
                            ReadStreamConfigCapabilities(streamConfig, modes);
                        }
                    }
                    finally
                    {
                        SafeRelease(pin);
                    }
                }

                return new PinQueryResult(true, modes);
            }
            catch
            {
                return new PinQueryResult(targetMoniker != null, modes);
            }
            finally
            {
                SafeRelease(enumPins);
                SafeRelease(filterObj);
                SafeRelease(targetMoniker);
                SafeRelease(enumMoniker);
                SafeRelease(devEnumObj);
            }
        }

        private static void ReadStreamConfigCapabilities(IAMStreamConfig streamConfig, List<NativePinMode> modes)
        {
            if (streamConfig.GetNumberOfCapabilities(out int count, out int capSize) != 0 || count <= 0)
                return;

            int allocSize = Math.Max(capSize, 256);
            IntPtr capsPtr = Marshal.AllocCoTaskMem(allocSize);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    IntPtr pmtPtr = IntPtr.Zero;
                    try
                    {
                        if (streamConfig.GetStreamCaps(i, out pmtPtr, capsPtr) != 0 || pmtPtr == IntPtr.Zero)
                            continue;

                        var mediaType = Marshal.PtrToStructure<AMMediaType>(pmtPtr);
                        if (mediaType.FormatPtr == IntPtr.Zero || mediaType.FormatSize <= 0)
                            continue;

                        int width = 0;
                        int height = 0;
                        int compression = 0;
                        long avgTimePerFrame = 0;

                        if (mediaType.FormatType == FORMAT_VideoInfo && mediaType.FormatSize >= Marshal.SizeOf<VideoInfoHeader>())
                        {
                            var vih = Marshal.PtrToStructure<VideoInfoHeader>(mediaType.FormatPtr);
                            width = vih.BmiHeader.Width;
                            height = Math.Abs(vih.BmiHeader.Height);
                            compression = vih.BmiHeader.Compression;
                            avgTimePerFrame = vih.AvgTimePerFrame;
                        }
                        else if (mediaType.FormatType == FORMAT_VideoInfo2 && mediaType.FormatSize >= Marshal.SizeOf<VideoInfoHeader2>())
                        {
                            var vih2 = Marshal.PtrToStructure<VideoInfoHeader2>(mediaType.FormatPtr);
                            width = vih2.BmiHeader.Width;
                            height = Math.Abs(vih2.BmiHeader.Height);
                            compression = vih2.BmiHeader.Compression;
                            avgTimePerFrame = vih2.AvgTimePerFrame;
                        }
                        else
                        {
                            continue;
                        }

                        if (width <= 0 || height <= 0)
                            continue;

                        double maxFps = 0;
                        if (avgTimePerFrame > 0)
                        {
                            maxFps = 10_000_000.0 / avgTimePerFrame;
                        }

                        // VIDEO_STREAM_CONFIG_CAPS.MinFrameInterval sits at offset 104 on x64/x86 (128-byte struct)
                        if (capSize >= 120)
                        {
                            long minInterval = Marshal.ReadInt64(capsPtr, 104);
                            if (minInterval > 0)
                            {
                                double capMaxFps = 10_000_000.0 / minInterval;
                                if (capMaxFps is > 1.0 and <= 240.0 && capMaxFps > maxFps)
                                {
                                    maxFps = capMaxFps;
                                }
                            }
                        }

                        if (maxFps is <= 1.0 or > 240.0)
                            maxFps = 30.0;

                        string pixelFmt = ResolvePixelFormat(compression, mediaType.SubType);
                        modes.Add(new NativePinMode(width, height, pixelFmt, maxFps));
                    }
                    finally
                    {
                        if (pmtPtr != IntPtr.Zero)
                        {
                            FreeMediaType(pmtPtr);
                        }
                    }
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(capsPtr);
            }
        }

        private static string ResolvePixelFormat(int biCompression, Guid subType)
        {
            if (biCompression != 0 && biCompression != 3)
            {
                string fromComp = DecodeFourCcInt(biCompression);
                if (!fromComp.Equals("BGR3", StringComparison.Ordinal))
                    return fromComp;
            }

            if (subType == MEDIASUBTYPE_RGB24) return "RGB24";
            if (subType == MEDIASUBTYPE_RGB32) return "RGB32";
            if (subType == MEDIASUBTYPE_RGB565) return "RGB565";

            // Check standard DirectShow FourCC subtype GUID: XXXXXXXX-0000-0010-8000-00AA00389B71
            var bytes = subType.ToByteArray();
            if (bytes.Length == 16)
            {
                bool matchesTail = true;
                for (int i = 0; i < 12; i++)
                {
                    if (bytes[4 + i] != FourCcGuidTail[i])
                    {
                        matchesTail = false;
                        break;
                    }
                }

                if (matchesTail)
                {
                    int fourCc = BitConverter.ToInt32(bytes, 0);
                    string fromSub = DecodeFourCcInt(fourCc);
                    if (!fromSub.Equals("BGR3", StringComparison.Ordinal))
                        return fromSub;
                }
            }

            return "RGB24";
        }

        private static string ReadFriendlyName(IMoniker moniker)
        {
            object? bagObj = null;
            try
            {
                Guid iidBag = IID_IPropertyBag;
                moniker.BindToStorage(null!, null!, ref iidBag, out bagObj);
                if (bagObj is IPropertyBag bag)
                {
                    object? val = null;
                    if (bag.Read("FriendlyName", ref val, IntPtr.Zero) == 0 && val is string s && !string.IsNullOrWhiteSpace(s))
                    {
                        return s.Trim();
                    }
                    val = null;
                    if (bag.Read("Description", ref val, IntPtr.Zero) == 0 && val is string d && !string.IsNullOrWhiteSpace(d))
                    {
                        return d.Trim();
                    }
                }
            }
            catch
            {
                // Fall back to empty name.
            }
            finally
            {
                SafeRelease(bagObj);
            }

            return string.Empty;
        }

        private static void FreeMediaType(IntPtr pmtPtr)
        {
            try
            {
                var mt = Marshal.PtrToStructure<AMMediaType>(pmtPtr);
                if (mt.FormatSize != 0 && mt.FormatPtr != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(mt.FormatPtr);
                }
                if (mt.UnkPtr != IntPtr.Zero)
                {
                    Marshal.Release(mt.UnkPtr);
                }
            }
            catch
            {
                // Best-effort cleanup.
            }
            finally
            {
                Marshal.FreeCoTaskMem(pmtPtr);
            }
        }

        private static void SafeRelease(object? comObj)
        {
            if (comObj != null && Marshal.IsComObject(comObj))
            {
                try { Marshal.ReleaseComObject(comObj); } catch { }
            }
        }

        [ComImport]
        [Guid("29840822-5B84-11D0-BD3B-00A0C911CE86")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICreateDevEnum
        {
            [PreserveSig]
            int CreateClassEnumerator(
                [In] ref Guid pType,
                [Out] out IEnumMoniker? ppEnumMoniker,
                [In] int dwFlags);
        }

        [ComImport]
        [Guid("55272A00-42CB-11CE-8135-00AA004BB851")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyBag
        {
            [PreserveSig]
            int Read(
                [In, MarshalAs(UnmanagedType.LPWStr)] string pszPropName,
                [In, Out, MarshalAs(UnmanagedType.Struct)] ref object? pVar,
                [In] IntPtr pErrorLog);

            [PreserveSig]
            int Write(
                [In, MarshalAs(UnmanagedType.LPWStr)] string pszPropName,
                [In] ref object pVar);
        }

        [ComImport]
        [Guid("56a86895-0ad4-11ce-b03a-0020af0ba770")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IBaseFilter
        {
            // IPersist
            [PreserveSig] int GetClassID(out Guid pClassID);
            // IMediaFilter
            [PreserveSig] int Stop();
            [PreserveSig] int Pause();
            [PreserveSig] int Run(long tStart);
            [PreserveSig] int GetState(int dwMilliSecsTimeout, out int filtState);
            [PreserveSig] int SetSyncSource(IntPtr pClock);
            [PreserveSig] int GetSyncSource(out IntPtr ppClock);
            // IBaseFilter
            [PreserveSig] int EnumPins(out IEnumPins? ppEnum);
            [PreserveSig] int FindPin([In, MarshalAs(UnmanagedType.LPWStr)] string Id, out IPin? ppPin);
            [PreserveSig] int QueryFilterInfo(IntPtr pInfo);
            [PreserveSig] int JoinFilterGraph(IntPtr pGraph, [In, MarshalAs(UnmanagedType.LPWStr)] string pName);
            [PreserveSig] int QueryVendorInfo([Out, MarshalAs(UnmanagedType.LPWStr)] out string pVendorInfo);
        }

        [ComImport]
        [Guid("56a86892-0ad4-11ce-b03a-0020af0ba770")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumPins
        {
            [PreserveSig]
            int Next(
                [In] int cPins,
                [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IPin[] ppPins,
                [In] IntPtr pcFetched);

            [PreserveSig] int Skip([In] int cPins);
            [PreserveSig] int Reset();
            [PreserveSig] int Clone(out IEnumPins? ppEnum);
        }

        [ComImport]
        [Guid("56a86891-0ad4-11ce-b03a-0020af0ba770")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPin
        {
            [PreserveSig] int Connect(IPin pReceivePin, IntPtr pmt);
            [PreserveSig] int ReceiveConnection(IPin pReceivePin, IntPtr pmt);
            [PreserveSig] int Disconnect();
            [PreserveSig] int ConnectedTo(out IPin? ppPin);
            [PreserveSig] int ConnectionMediaType(IntPtr pmt);
            [PreserveSig] int QueryPinInfo(IntPtr pInfo);
            [PreserveSig] int QueryDirection(out int pPinDir);
        }

        [ComImport]
        [Guid("C6E13340-30AC-11d0-A18C-00A0C9118956")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAMStreamConfig
        {
            [PreserveSig] int SetFormat(IntPtr pmt);
            [PreserveSig] int GetFormat(out IntPtr ppmt);
            [PreserveSig] int GetNumberOfCapabilities(out int piCount, out int piSize);
            [PreserveSig] int GetStreamCaps([In] int iIndex, [Out] out IntPtr ppmt, [In] IntPtr pSCC);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AMMediaType
        {
            public Guid MajorType;
            public Guid SubType;
            [MarshalAs(UnmanagedType.Bool)] public bool FixedSizeSamples;
            [MarshalAs(UnmanagedType.Bool)] public bool TemporalCompression;
            public int SampleSize;
            public Guid FormatType;
            public IntPtr UnkPtr;
            public int FormatSize;
            public IntPtr FormatPtr;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RectStruct
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public int Size;
            public int Width;
            public int Height;
            public short Planes;
            public short BitCount;
            public int Compression;
            public int SizeImage;
            public int XPelsPerMeter;
            public int YPelsPerMeter;
            public int ClrUsed;
            public int ClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct VideoInfoHeader
        {
            public RectStruct SrcRect;
            public RectStruct TargetRect;
            public int BitRate;
            public int BitErrorRate;
            public long AvgTimePerFrame;
            public BitmapInfoHeader BmiHeader;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct VideoInfoHeader2
        {
            public RectStruct SrcRect;
            public RectStruct TargetRect;
            public int BitRate;
            public int BitErrorRate;
            public long AvgTimePerFrame;
            public int InterlaceFlags;
            public int CopyProtectFlags;
            public int PictAspectRatioX;
            public int PictAspectRatioY;
            public int ControlFlags;
            public int Reserved2;
            public BitmapInfoHeader BmiHeader;
        }
    }
}
