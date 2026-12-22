using OpenCvSharp;

namespace FireGuardAI.Core.Models;

public static class YoloClasses
{
    public static readonly string[] Names = { "fire", "light", "nonfire", "smoke" };

    public static readonly string[] ColorsHex =
    {
        "#FF3B30", // 0: fire (Red)
        "#FACC15", // 1: light (Amber/Yellow)
        "#38BDF8", // 2: nonfire (Sky Blue)
        "#A855F7", // 3: smoke (Purple)
    };

    public static string GetName(int classId)
        => classId >= 0 && classId < Names.Length ? Names[classId] : $"class_{classId}";

    public static string GetColorHex(int classId)
        => classId >= 0 && classId < ColorsHex.Length ? ColorsHex[classId] : "#FFFFFF";

    public static Scalar GetBgrColor(int classId) => classId switch
    {
        0 => new Scalar(48, 59, 255),   // fire    #FF3B30 -> BGR
        1 => new Scalar(21, 204, 250),  // light   #FACC15 -> BGR
        2 => new Scalar(248, 189, 56),  // nonfire #38BDF8 -> BGR
        3 => new Scalar(247, 85, 168),  // smoke   #A855F7 -> BGR
        _ => new Scalar(255, 255, 255),
    };
}

public sealed record DetectionResult(
    int ClassId,
    string ClassName,
    float Confidence,
    Rect BoundingBox,
    string ColorHex)
{
    public string DisplayLabel => $"{ClassName} {Confidence * 100f:0.0}%";
    public string BoxSummary => $"[{BoundingBox.X}, {BoundingBox.Y}, {BoundingBox.Right}, {BoundingBox.Bottom}]";
}
