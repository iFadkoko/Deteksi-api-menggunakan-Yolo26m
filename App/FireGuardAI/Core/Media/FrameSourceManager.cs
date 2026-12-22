using System.Diagnostics;
using System.IO;
using System.Management;
using OpenCvSharp;

namespace FireGuardAI.Core.Media;

public sealed record CameraInfo(int Index, string Name)
{
    public override string ToString() => $"{Index}: {Name}";
}

public sealed class FrameSourceManager : IDisposable
{
    private VideoCapture? _capture;
    private readonly object _capLock = new();
    private bool _isImageMode;
    private Mat? _staticImage;
    private readonly Stopwatch _framePacer = Stopwatch.StartNew();
    private double _lastDispatchMs;

    public string ActiveSourceLabel { get; private set; } = "Idle";
    public int NegotiatedWidth { get; private set; }
    public int NegotiatedHeight { get; private set; }
    public double NegotiatedFps { get; private set; }
    public string NegotiatedFourCc { get; private set; } = "—";
    public string CaptureApiName { get; private set; } = "None";

    /// <summary>
    /// Optional FPS ceiling (0 = Unlimited, 60 / 30 / 15 for Balanced / Battery Eco throttling).
    /// </summary>
    public int TargetFpsCeiling { get; set; }

    public bool IsOpened
    {
        get
        {
            lock (_capLock)
            {
                return _isImageMode ? _staticImage != null : (_capture?.IsOpened() ?? false);
            }
        }
    }

    public static List<CameraInfo> EnumerateCameras()
    {
        var result = new List<CameraInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'Camera' OR PNPClass = 'Image'");
            int idx = 0;
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(name))
                {
                    result.Add(new CameraInfo(idx++, name));
                }
            }
        }
        catch
        {
            // Ignore WMI enumeration failure.
        }

        if (result.Count == 0)
        {
            result.Add(new CameraInfo(0, "Default Webcam"));
        }
        return result;
    }

    public void StartWebcam(int index, int width = 1280, int height = 720)
    {
        int requestedFps = TargetFpsCeiling > 0 ? Math.Min(60, TargetFpsCeiling) : 60;
        OpenWebcam(index, width, height, requestedFps);
    }

    public void OpenWebcam(int cameraIndex, int width = 1280, int height = 720, int fps = 30)
    {
        Close();
        lock (_capLock)
        {
            string apiName = "DirectShow";
            var cap = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
            if (!cap.IsOpened())
            {
                cap.Dispose();
                apiName = "MediaFoundation";
                cap = new VideoCapture(cameraIndex, VideoCaptureAPIs.MSMF);
            }
            if (!cap.IsOpened())
            {
                cap.Dispose();
                apiName = "Auto";
                cap = new VideoCapture(cameraIndex, VideoCaptureAPIs.ANY);
            }
            if (!cap.IsOpened())
            {
                cap.Dispose();
                throw new InvalidOperationException($"Webcam index {cameraIndex} could not be opened.");
            }

            if (width >= 1280)
            {
                cap.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));
            }
            cap.Set(VideoCaptureProperties.FrameWidth, width);
            cap.Set(VideoCaptureProperties.FrameHeight, height);
            cap.Set(VideoCaptureProperties.Fps, fps);
            cap.Set(VideoCaptureProperties.BufferSize, 1);

            NegotiatedWidth = (int)Math.Round(cap.Get(VideoCaptureProperties.FrameWidth));
            NegotiatedHeight = (int)Math.Round(cap.Get(VideoCaptureProperties.FrameHeight));
            double actualFps = cap.Get(VideoCaptureProperties.Fps);
            NegotiatedFps = actualFps is > 1.0 and <= 240.0 ? Math.Round(actualFps, 1) : fps;
            NegotiatedFourCc = CameraCapabilityProber.DecodeFourCc(cap.Get(VideoCaptureProperties.FourCC));
            CaptureApiName = apiName;

            _capture = cap;
            _isImageMode = false;
            _lastDispatchMs = 0;
            _framePacer.Restart();
            ActiveSourceLabel = $"CAM-{cameraIndex + 1:00}  //  {NegotiatedWidth}×{NegotiatedHeight} {NegotiatedFourCc}";
        }
    }

    public void OpenVideoFile(string filePath)
    {
        Close();
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Video file not found: {filePath}", filePath);

        lock (_capLock)
        {
            var cap = new VideoCapture(filePath);
            if (!cap.IsOpened())
            {
                cap.Dispose();
                throw new InvalidOperationException($"Cannot decode video file: {filePath}");
            }

            NegotiatedWidth = (int)Math.Round(cap.Get(VideoCaptureProperties.FrameWidth));
            NegotiatedHeight = (int)Math.Round(cap.Get(VideoCaptureProperties.FrameHeight));
            double actualFps = cap.Get(VideoCaptureProperties.Fps);
            NegotiatedFps = actualFps is > 1.0 and <= 240.0 ? Math.Round(actualFps, 1) : 30.0;
            NegotiatedFourCc = CameraCapabilityProber.DecodeFourCc(cap.Get(VideoCaptureProperties.FourCC));
            CaptureApiName = "FFmpeg";

            _capture = cap;
            _isImageMode = false;
            _lastDispatchMs = 0;
            _framePacer.Restart();
            ActiveSourceLabel = $"VIDEO  //  {Path.GetFileName(filePath)}";
        }
    }

    public void OpenRtsp(string rtspUrl)
    {
        Close();
        if (string.IsNullOrWhiteSpace(rtspUrl))
            throw new ArgumentException("RTSP URL cannot be empty.", nameof(rtspUrl));

        lock (_capLock)
        {
            var cap = new VideoCapture(rtspUrl, VideoCaptureAPIs.FFMPEG);
            if (!cap.IsOpened())
            {
                cap.Dispose();
                throw new InvalidOperationException($"Failed to connect to RTSP stream: {rtspUrl}");
            }
            cap.Set(VideoCaptureProperties.BufferSize, 1);

            NegotiatedWidth = (int)Math.Round(cap.Get(VideoCaptureProperties.FrameWidth));
            NegotiatedHeight = (int)Math.Round(cap.Get(VideoCaptureProperties.FrameHeight));
            double actualFps = cap.Get(VideoCaptureProperties.Fps);
            NegotiatedFps = actualFps is > 1.0 and <= 240.0 ? Math.Round(actualFps, 1) : 25.0;
            NegotiatedFourCc = CameraCapabilityProber.DecodeFourCc(cap.Get(VideoCaptureProperties.FourCC));
            CaptureApiName = "RTSP/FFmpeg";

            _capture = cap;
            _isImageMode = false;
            _lastDispatchMs = 0;
            _framePacer.Restart();
            ActiveSourceLabel = "RTSP  //  CCTV Stream";
        }
    }

    public Mat OpenImage(string imagePath)
    {
        Close();
        if (!File.Exists(imagePath))
            throw new FileNotFoundException($"Image file not found: {imagePath}", imagePath);

        var mat = Cv2.ImRead(imagePath, ImreadModes.Color);
        if (mat.Empty())
        {
            mat.Dispose();
            throw new InvalidOperationException($"Failed to decode image file: {imagePath}");
        }

        lock (_capLock)
        {
            _staticImage = mat;
            _isImageMode = true;
            NegotiatedWidth = mat.Width;
            NegotiatedHeight = mat.Height;
            NegotiatedFps = 0;
            NegotiatedFourCc = "BGR3";
            CaptureApiName = "Image";
            ActiveSourceLabel = $"IMAGE  //  {Path.GetFileName(imagePath)}  //  {mat.Width}×{mat.Height}";
            return mat.Clone();
        }
    }

    public bool TryReadFrame(out Mat? frame, bool loopVideo = true)
    {
        frame = null;

        // Enforce TargetFpsCeiling cleanly OUTSIDE _capLock so Close() is never stalled
        int ceiling = TargetFpsCeiling;
        if (ceiling > 0 && !_isImageMode)
        {
            double minIntervalMs = 1000.0 / ceiling;
            double nowMs = _framePacer.Elapsed.TotalMilliseconds;
            double elapsedSinceLast = nowMs - _lastDispatchMs;
            if (_lastDispatchMs > 0 && elapsedSinceLast < minIntervalMs)
            {
                int sleepMs = (int)Math.Ceiling(minIntervalMs - elapsedSinceLast);
                if (sleepMs > 0)
                {
                    Thread.Sleep(Math.Min(sleepMs, 100));
                    if (_framePacer.Elapsed.TotalMilliseconds - _lastDispatchMs < minIntervalMs - 1.0)
                    {
                        return false;
                    }
                }
            }
        }

        lock (_capLock)
        {
            if (_isImageMode)
            {
                if (_staticImage == null) return false;
                frame = _staticImage.Clone();
                return true;
            }

            if (_capture == null || !_capture.IsOpened())
                return false;

            var mat = new Mat();
            bool ok = _capture.Read(mat);
            if (!ok || mat.Empty())
            {
                if (loopVideo && ActiveSourceLabel.StartsWith("VIDEO", StringComparison.Ordinal))
                {
                    _capture.Set(VideoCaptureProperties.PosFrames, 0);
                    ok = _capture.Read(mat);
                }
            }

            if (!ok || mat.Empty())
            {
                mat.Dispose();
                return false;
            }

            _lastDispatchMs = _framePacer.Elapsed.TotalMilliseconds;
            frame = mat;
            return true;
        }
    }

    public void Close()
    {
        lock (_capLock)
        {
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;

            _staticImage?.Dispose();
            _staticImage = null;
            _isImageMode = false;
            NegotiatedWidth = 0;
            NegotiatedHeight = 0;
            NegotiatedFps = 0;
            NegotiatedFourCc = "—";
            CaptureApiName = "None";
            _lastDispatchMs = 0;
            ActiveSourceLabel = "Idle";
        }
    }

    public void Dispose() => Close();
}
