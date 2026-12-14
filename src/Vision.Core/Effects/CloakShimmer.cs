using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Effects;

public sealed class CloakShimmer : IDisposable
{
    private const float Amplitude = 6f;
    private const float Wavelength = 28f;
    private const float Speed = 4f;
    private const int EdgeWidth = 25;
    private const double Highlight = 18;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _rowOffset = new(H, 1, MatType.CV_32FC1);
    private readonly Mat _columnOffset = new(1, W, MatType.CV_32FC1);
    private readonly Mat _rowWide = new();
    private readonly Mat _columnTall = new();
    private readonly Mat _mapX = new();
    private readonly Mat _mapY = new();
    private readonly Mat _refracted = new();
    private readonly Mat _threshold = new();
    private readonly Mat _band8 = new();
    private readonly Mat _band = new();
    private readonly Mat _inverse = new();
    private readonly Mat _blended = new();
    private readonly Mat _highlight = new();
    private readonly Mat _highlight3 = new();
    private readonly Mat _kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(EdgeWidth, EdgeWidth));

    public CloakShimmer()
    {
        var xs = new float[W * H];
        var ys = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                xs[y * W + x] = x;
                ys[y * W + x] = y;
            }

        using (var gx = Mat.FromPixelData(H, W, MatType.CV_32FC1, xs)) _gridX = gx.Clone();
        using (var gy = Mat.FromPixelData(H, W, MatType.CV_32FC1, ys)) _gridY = gy.Clone();
    }

    public void Apply(Mat scene, Mat personMask)
    {
        float t = (float)Stopwatch.GetElapsedTime(_start).TotalSeconds * Speed;

        for (int y = 0; y < H; y++)
            _rowOffset.Set(y, 0, Amplitude * MathF.Sin(y / Wavelength + t));
        for (int x = 0; x < W; x++)
            _columnOffset.Set(0, x, Amplitude * MathF.Cos(x / Wavelength + t * 0.8f));

        Cv2.Repeat(_rowOffset, 1, W, _rowWide);
        Cv2.Repeat(_columnOffset, H, 1, _columnTall);
        Cv2.Add(_gridX, _rowWide, _mapX);
        Cv2.Add(_gridY, _columnTall, _mapY);
        Cv2.Remap(scene, _refracted, _mapX, _mapY, InterpolationFlags.Linear, BorderTypes.Reflect);

        Cv2.Threshold(personMask, _threshold, 0.3, 255, ThresholdTypes.Binary);
        _threshold.ConvertTo(_band8, MatType.CV_8UC1);
        Cv2.MorphologyEx(_band8, _band8, MorphTypes.Gradient, _kernel);
        Cv2.GaussianBlur(_band8, _band8, new Size(0, 0), EdgeWidth / 3.0);
        _band8.ConvertTo(_band, MatType.CV_32F, 1.0 / 255);
        _band.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);

        Cv2.BlendLinear(_refracted, scene, _band, _inverse, _blended);
        _band.ConvertTo(_highlight, MatType.CV_8UC1, Highlight);
        Cv2.CvtColor(_highlight, _highlight3, ColorConversionCodes.GRAY2BGR);
        Cv2.Add(_blended, _highlight3, scene);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _gridX, _gridY, _rowOffset, _columnOffset, _rowWide, _columnTall, _mapX, _mapY,
                                    _refracted, _threshold, _band8, _band, _inverse, _blended, _highlight, _highlight3, _kernel })
            mat.Dispose();
    }
}