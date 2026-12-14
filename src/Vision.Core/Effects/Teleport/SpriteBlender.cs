using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport;

public static class SpriteBlender
{
    public static void Draw(Mat output, Mat color, Mat alpha, Point2f center, float width, float angle, float opacity, bool flip = false)
    {
        if (opacity <= 0.01f) return;

        int w = Math.Max(6, (int)width);
        int h = Math.Max(4, (int)(width * alpha.Rows / alpha.Cols));
        int side = (int)MathF.Ceiling(MathF.Sqrt(w * w + h * h));

        using var canvasColor = new Mat(side, side, MatType.CV_8UC3, Scalar.All(0));
        using var canvasAlpha = new Mat(side, side, MatType.CV_32FC1, Scalar.All(0));
        var slot = new Rect((side - w) / 2, (side - h) / 2, w, h);
        using (var colorSlot = new Mat(canvasColor, slot))
        using (var alphaSlot = new Mat(canvasAlpha, slot))
        {
            Cv2.Resize(color, colorSlot, new Size(w, h), 0, 0, InterpolationFlags.Area);
            Cv2.Resize(alpha, alphaSlot, new Size(w, h), 0, 0, InterpolationFlags.Area);
        }

        if (flip)
        {
            Cv2.Flip(canvasColor, canvasColor, FlipMode.Y);
            Cv2.Flip(canvasAlpha, canvasAlpha, FlipMode.Y);
        }

        using var rotatedColor = new Mat();
        using var rotatedAlpha = new Mat();
        if (MathF.Abs(angle) > 0.5f)
        {
            using var rotation = Cv2.GetRotationMatrix2D(new Point2f(side / 2f, side / 2f), angle, 1.0);
            Cv2.WarpAffine(canvasColor, rotatedColor, rotation, canvasColor.Size(), InterpolationFlags.Linear);
            Cv2.WarpAffine(canvasAlpha, rotatedAlpha, rotation, canvasAlpha.Size(), InterpolationFlags.Linear);
        }
        else
        {
            canvasColor.CopyTo(rotatedColor);
            canvasAlpha.CopyTo(rotatedAlpha);
        }

        var target = new Rect((int)(center.X - side / 2f), (int)(center.Y - side / 2f), side, side);
        var visible = target & new Rect(0, 0, output.Cols, output.Rows);
        if (visible.Width <= 0 || visible.Height <= 0) return;

        var source = new Rect(visible.X - target.X, visible.Y - target.Y, visible.Width, visible.Height);
        using var colorPart = new Mat(rotatedColor, source);
        using var alphaPart = new Mat(rotatedAlpha, source);
        using var weight = new Mat();
        using var inverse = new Mat();
        alphaPart.ConvertTo(weight, MatType.CV_32F, opacity);
        weight.ConvertTo(inverse, MatType.CV_32F, -1.0, 1.0);

        using var region = new Mat(output, visible);
        Cv2.BlendLinear(colorPart, region, weight, inverse, region);
    }
}
