using System.IO;
using FireGuardAI.Core.Models;
using OpenCvSharp;

namespace FireGuardAI.Core.Media;

/// <summary>
/// Renders strictly sharp 0px-radius 2px bounding boxes and flush class/confidence tags ONLY.
/// By v2 design spec, ZERO FPS HUD, ZERO Active/Idle badge, and ZERO resolution overlays
/// are ever drawn inside the camera image.
/// </summary>
public static class OverlayRenderer
{
    public static Mat DrawDetections(Mat sourceBgr, IReadOnlyList<DetectionResult> detections)
    {
        var canvas = sourceBgr.Clone();
        if (detections.Count == 0)
        {
            return canvas;
        }

        double scale = Math.Clamp(Math.Min(canvas.Width, canvas.Height) / 720.0, 0.75, 1.8);
        int boxThickness = canvas.Width >= 2560 ? 3 : 2;
        double fontScale = 0.54 * scale;
        int fontThickness = Math.Max(1, (int)Math.Round(1.5 * scale));

        foreach (var det in detections)
        {
            var box = ClampRect(det.BoundingBox, canvas.Width, canvas.Height);
            var color = YoloClasses.GetBgrColor(det.ClassId);

            // Strict 0px sharp 2px bounding box rectangle (zero corner brackets, zero translucent fills)
            Cv2.Rectangle(canvas, box, color, boxThickness, LineTypes.Link8);

            // Sharp 0px flush label tag directly above box top-left: e.g. "FIRE 94%" / "SMOKE 87%"
            string label = $"{det.ClassName.ToUpperInvariant()} {det.Confidence * 100f:0}%";
            var textSize = Cv2.GetTextSize(label, HersheyFonts.HersheySimplex, fontScale, fontThickness, out int baseline);
            int padX = Math.Max(6, (int)Math.Round(7 * scale));
            int padY = Math.Max(4, (int)Math.Round(5 * scale));
            int labelW = textSize.Width + padX * 2;
            int labelH = textSize.Height + baseline + padY * 2;

            int lx = Math.Clamp(box.X, 0, Math.Max(0, canvas.Width - labelW));
            int ly = box.Y - labelH;
            if (ly < 0)
            {
                ly = Math.Clamp(box.Y, 0, Math.Max(0, canvas.Height - labelH));
            }

            var labelRect = new Rect(lx, ly, Math.Min(labelW, canvas.Width - lx), Math.Min(labelH, canvas.Height - ly));
            Cv2.Rectangle(canvas, labelRect, color, -1, LineTypes.Link8);

            var textColor = det.ClassId == 1 ? new Scalar(9, 9, 11) : new Scalar(255, 255, 255);
            Cv2.PutText(
                canvas,
                label,
                new Point(labelRect.X + padX, labelRect.Y + textSize.Height + padY - 1),
                HersheyFonts.HersheySimplex,
                fontScale,
                textColor,
                fontThickness,
                LineTypes.AntiAlias);
        }

        return canvas;
    }

    private static Rect ClampRect(Rect r, int maxW, int maxH)
    {
        int x = Math.Clamp(r.X, 0, Math.Max(0, maxW - 1));
        int y = Math.Clamp(r.Y, 0, Math.Max(0, maxH - 1));
        int w = Math.Clamp(r.Width, 1, Math.Max(1, maxW - x));
        int h = Math.Clamp(r.Height, 1, Math.Max(1, maxH - y));
        return new Rect(x, y, w, h);
    }

    public static string SaveSnapshot(Mat annotatedBgr, string prefix = "detection", string? customDirectory = null)
    {
        string dir;
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            dir = Path.IsPathRooted(customDirectory)
                ? customDirectory
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    "FireGuardAI",
                    customDirectory);
        }
        else
        {
            dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                "FireGuardAI",
                "Screenshots");
        }

        Directory.CreateDirectory(dir);
        string filename = $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.jpg";
        string fullPath = Path.Combine(dir, filename);
        Cv2.ImWrite(fullPath, annotatedBgr, new ImageEncodingParam(ImwriteFlags.JpegQuality, 95));
        return fullPath;
    }
}
