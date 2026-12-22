using FireGuardAI.Core.Models;
using OpenCvSharp;

namespace FireGuardAI.Core.Inference;

public static class YoloPostProcessor
{
    private const int DefaultNumClasses = 4;

    /// <summary>
    /// Decodes YOLO raw output tensors in either format:
    /// - Standard YOLOv8/v11/v26 head: [1, 4 + numClasses, numAnchors] (e.g., [1, 8, 8400])
    /// - Transposed / End-to-End head: [1, numAnchors, 4 + numClasses] or [1, maxDet, 6]
    /// Includes strict NaN/Infinity guards to prevent crashes on OpenVINO/DirectML anomalies.
    /// </summary>
    public static List<DetectionResult> DecodeAndNms(
        ReadOnlySpan<float> rawOutput,
        int[] dims,
        LetterboxInfo letterbox,
        float confThreshold,
        float iouThreshold,
        HashSet<int> enabledClasses,
        int maxDetections = 50)
    {
        if (dims.Length < 2 || rawOutput.IsEmpty)
            return new List<DetectionResult>();

        int dim1 = dims.Length == 3 ? dims[1] : dims[0];
        int dim2 = dims.Length == 3 ? dims[2] : dims[1];

        var candidates = new List<DetectionResult>(64);

        // Case A: End-to-end NMS output [1, N, 6] -> [x1, y1, x2, y2, score, classId]
        if (dim2 == 6 && dim1 <= 1000)
        {
            for (int i = 0; i < dim1; i++)
            {
                int off = i * 6;
                float x1 = rawOutput[off];
                float y1 = rawOutput[off + 1];
                float x2 = rawOutput[off + 2];
                float y2 = rawOutput[off + 3];
                float score = rawOutput[off + 4];
                float clsRaw = rawOutput[off + 5];

                if (!IsFinite(x1, y1, x2, y2, score, clsRaw)) continue;
                int classId = (int)Math.Round(clsRaw);
                if (score < confThreshold || !enabledClasses.Contains(classId)) continue;

                var rect = UnletterboxXyxy(x1, y1, x2, y2, letterbox);
                if (rect.Width < 2 || rect.Height < 2) continue;

                candidates.Add(new DetectionResult(
                    classId,
                    YoloClasses.GetName(classId),
                    score,
                    rect,
                    YoloClasses.GetColorHex(classId)));
            }
            return candidates.OrderByDescending(c => c.Confidence).Take(maxDetections).ToList();
        }

        // Case B: Standard [1, 4 + nc, numAnchors] (e.g., [1, 8, 8400])
        if (dim1 >= 5 && dim1 <= 128 && dim2 > dim1)
        {
            int numClasses = dim1 - 4;
            int numAnchors = dim2;

            for (int a = 0; a < numAnchors; a++)
            {
                float bestScore = confThreshold;
                int bestClass = -1;

                for (int c = 0; c < numClasses; c++)
                {
                    if (!enabledClasses.Contains(c)) continue;
                    float score = rawOutput[(4 + c) * numAnchors + a];
                    if (float.IsNaN(score) || float.IsInfinity(score)) continue;
                    if (score >= bestScore)
                    {
                        bestScore = score;
                        bestClass = c;
                    }
                }

                if (bestClass < 0) continue;

                float cx = rawOutput[a];
                float cy = rawOutput[numAnchors + a];
                float w = rawOutput[2 * numAnchors + a];
                float h = rawOutput[3 * numAnchors + a];

                if (!IsFinite(cx, cy, w, h) || w <= 1f || h <= 1f) continue;

                var rect = UnletterboxCxCyWh(cx, cy, w, h, letterbox);
                if (rect.Width < 2 || rect.Height < 2) continue;

                candidates.Add(new DetectionResult(
                    bestClass,
                    YoloClasses.GetName(bestClass),
                    bestScore,
                    rect,
                    YoloClasses.GetColorHex(bestClass)));
            }
        }
        // Case C: Transposed [1, numAnchors, 4 + nc]
        else if (dim2 >= 5 && dim2 <= 128 && dim1 >= dim2)
        {
            int numAnchors = dim1;
            int stride = dim2;
            int numClasses = Math.Max(DefaultNumClasses, stride - 4);

            for (int a = 0; a < numAnchors; a++)
            {
                int off = a * stride;
                float bestScore = confThreshold;
                int bestClass = -1;

                for (int c = 0; c < Math.Min(numClasses, stride - 4); c++)
                {
                    if (!enabledClasses.Contains(c)) continue;
                    float score = rawOutput[off + 4 + c];
                    if (float.IsNaN(score) || float.IsInfinity(score)) continue;
                    if (score >= bestScore)
                    {
                        bestScore = score;
                        bestClass = c;
                    }
                }

                if (bestClass < 0) continue;

                float cx = rawOutput[off];
                float cy = rawOutput[off + 1];
                float w = rawOutput[off + 2];
                float h = rawOutput[off + 3];

                if (!IsFinite(cx, cy, w, h) || w <= 1f || h <= 1f) continue;

                var rect = UnletterboxCxCyWh(cx, cy, w, h, letterbox);
                if (rect.Width < 2 || rect.Height < 2) continue;

                candidates.Add(new DetectionResult(
                    bestClass,
                    YoloClasses.GetName(bestClass),
                    bestScore,
                    rect,
                    YoloClasses.GetColorHex(bestClass)));
            }
        }

        return ApplyClassAwareNms(candidates, iouThreshold, maxDetections);
    }

    private static List<DetectionResult> ApplyClassAwareNms(List<DetectionResult> candidates, float iouThreshold, int maxDetections)
    {
        if (candidates.Count == 0) return candidates;

        var sorted = candidates.OrderByDescending(c => c.Confidence).ToList();
        var selected = new List<DetectionResult>(Math.Min(maxDetections, sorted.Count));
        var suppressed = new bool[sorted.Count];

        for (int i = 0; i < sorted.Count && selected.Count < maxDetections; i++)
        {
            if (suppressed[i]) continue;
            var current = sorted[i];
            selected.Add(current);

            for (int j = i + 1; j < sorted.Count; j++)
            {
                if (suppressed[j]) continue;
                if (sorted[j].ClassId != current.ClassId) continue;

                if (ComputeIoU(current.BoundingBox, sorted[j].BoundingBox) > iouThreshold)
                {
                    suppressed[j] = true;
                }
            }
        }

        return selected;
    }

    private static float ComputeIoU(Rect a, Rect b)
    {
        int x1 = Math.Max(a.X, b.X);
        int y1 = Math.Max(a.Y, b.Y);
        int x2 = Math.Min(a.Right, b.Right);
        int y2 = Math.Min(a.Bottom, b.Bottom);

        int interW = Math.Max(0, x2 - x1);
        int interH = Math.Max(0, y2 - y1);
        float interArea = interW * interH;
        if (interArea <= 0f) return 0f;

        float unionArea = a.Width * a.Height + b.Width * b.Height - interArea;
        return unionArea > 0f ? interArea / unionArea : 0f;
    }

    private static Rect UnletterboxCxCyWh(float cx, float cy, float w, float h, LetterboxInfo lb)
        => UnletterboxXyxy(cx - w * 0.5f, cy - h * 0.5f, cx + w * 0.5f, cy + h * 0.5f, lb);

    private static Rect UnletterboxXyxy(float x1, float y1, float x2, float y2, LetterboxInfo lb)
    {
        // Guard against normalized [0..1] coords in case a custom model outputs normalized boxes
        if (x2 <= 1.5f && y2 <= 1.5f && x1 >= -0.2f && y1 >= -0.2f)
        {
            x1 *= lb.InputSize;
            y1 *= lb.InputSize;
            x2 *= lb.InputSize;
            y2 *= lb.InputSize;
        }

        int rx1 = Clamp((int)Math.Round((x1 - lb.PadLeft) / lb.Scale), 0, lb.OriginalWidth - 1);
        int ry1 = Clamp((int)Math.Round((y1 - lb.PadTop) / lb.Scale), 0, lb.OriginalHeight - 1);
        int rx2 = Clamp((int)Math.Round((x2 - lb.PadLeft) / lb.Scale), 0, lb.OriginalWidth);
        int ry2 = Clamp((int)Math.Round((y2 - lb.PadTop) / lb.Scale), 0, lb.OriginalHeight);

        return new Rect(rx1, ry1, Math.Max(0, rx2 - rx1), Math.Max(0, ry2 - ry1));
    }

    private static int Clamp(int value, int min, int max)
        => value < min ? min : (value > max ? max : value);

    private static bool IsFinite(float a, float b, float c, float d)
        => float.IsFinite(a) && float.IsFinite(b) && float.IsFinite(c) && float.IsFinite(d);

    private static bool IsFinite(float a, float b, float c, float d, float e, float f)
        => IsFinite(a, b, c, d) && float.IsFinite(e) && float.IsFinite(f);
}
