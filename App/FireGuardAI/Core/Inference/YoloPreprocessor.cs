using OpenCvSharp;

namespace FireGuardAI.Core.Inference;

public readonly record struct LetterboxInfo(
    float Scale,
    int PadLeft,
    int PadTop,
    int OriginalWidth,
    int OriginalHeight,
    int InputSize);

public static class YoloPreprocessor
{
    private static readonly Scalar PadColor = new(114, 114, 114);

    public static LetterboxInfo PrepareChwFloatBuffer(Mat bgrFrame, int inputSize, float[] destinationBuffer)
    {
        int origW = bgrFrame.Width;
        int origH = bgrFrame.Height;

        float scale = Math.Min((float)inputSize / origW, (float)inputSize / origH);
        int newW = Math.Max(1, (int)Math.Round(origW * scale));
        int newH = Math.Max(1, (int)Math.Round(origH * scale));

        int padLeft = (inputSize - newW) / 2;
        int padTop = (inputSize - newH) / 2;
        int padRight = inputSize - newW - padLeft;
        int padBottom = inputSize - newH - padTop;

        using var resized = new Mat();
        Cv2.Resize(bgrFrame, resized, new Size(newW, newH), 0, 0, InterpolationFlags.Linear);

        using var padded = new Mat();
        Cv2.CopyMakeBorder(resized, padded, padTop, padBottom, padLeft, padRight, BorderTypes.Constant, PadColor);

        int channelSize = inputSize * inputSize;
        const float inv255 = 1f / 255f;

        unsafe
        {
            byte* basePtr = padded.DataPointer;
            int step = (int)padded.Step();

            for (int y = 0; y < inputSize; y++)
            {
                byte* rowPtr = basePtr + y * step;
                int rowOffset = y * inputSize;
                for (int x = 0; x < inputSize; x++)
                {
                    int px = x * 3;
                    int dstIdx = rowOffset + x;
                    // BGR -> RGB normalized [0,1] in CHW layout
                    destinationBuffer[dstIdx] = rowPtr[px + 2] * inv255;
                    destinationBuffer[channelSize + dstIdx] = rowPtr[px + 1] * inv255;
                    destinationBuffer[2 * channelSize + dstIdx] = rowPtr[px] * inv255;
                }
            }
        }

        return new LetterboxInfo(scale, padLeft, padTop, origW, origH, inputSize);
    }
}
