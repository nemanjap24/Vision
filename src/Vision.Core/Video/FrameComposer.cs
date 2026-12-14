using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

using OpenCvSharp;

namespace Vision.Desktop.Video;

public sealed class FrameComposer : IDisposable
{
    private readonly Mat _canvas = new(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3);
    private readonly Mat _rotated = new();
    private readonly Mat _scaled = new();

    public bool Compose(byte[] jpeg, int rotation, bool mirror, byte[] output)
    {
        using var decoded = Cv2.ImDecode(jpeg, ImreadModes.Color);
        return !decoded.Empty() && Compose(decoded, rotation, mirror, output);
    }

    public bool Compose(Mat image, int rotation, bool mirror, byte[] output)
    {
        var source = image;
        if (rotation != 0)
        {
            Cv2.Rotate(image, _rotated, rotation switch
            {
                90 => RotateFlags.Rotate90Clockwise,
                180 => RotateFlags.Rotate180,
                _ => RotateFlags.Rotate90Counterclockwise,
            });
            source = _rotated;
        }

        if (mirror)
            Cv2.Flip(source, source, FlipMode.Y);

        double scale = Math.Min((double)OutputFormat.Width / source.Width,
                                (double)OutputFormat.Height / source.Height);
        int width = Math.Max(1, (int)Math.Round(source.Width * scale));
        int height = Math.Max(1, (int)Math.Round(source.Height * scale));

        Cv2.Resize(source, _scaled, new Size(width, height), 0, 0,
            scale < 1 ? InterpolationFlags.Area : InterpolationFlags.Linear);

        _canvas.SetTo(Scalar.Black);
        var area = new Rect((OutputFormat.Width - width) / 2, (OutputFormat.Height - height) / 2, width, height);
        using (var target = new Mat(_canvas, area))
            _scaled.CopyTo(target);

        Marshal.Copy(_canvas.Data, output, 0, OutputFormat.BufferSize);
        return true;
    }

    public void Dispose()
    {
        _canvas.Dispose();
        _rotated.Dispose();
        _scaled.Dispose();
    }
}