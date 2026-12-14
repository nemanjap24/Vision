using System;
using System.Collections.Generic;
using System.Text;

using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Concealment;

public sealed class InpaintConcealment : IConcealment
{
    private const int Scale = 4;
    private const float MaskThreshold = 0.25f;
    private const int GrowPixels = 4;
    private const double InpaintRadius = 5;
    private const double TemporalSmoothing = 0.5;

    private readonly Size _smallSize = new(OutputFormat.Width / Scale, OutputFormat.Height / Scale);
    private readonly Mat _kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(GrowPixels * 2 + 1, GrowPixels * 2 + 1));
    private readonly Mat _frameSmall = new();
    private readonly Mat _maskSmall = new();
    private readonly Mat _mask8 = new();
    private readonly Mat _filledSmall = new();
    private readonly Mat _previous = new();
    private readonly Mat _filled = new();
    private readonly Mat _blendMask8 = new();
    private readonly Mat _weights = new();
    private readonly Mat _inverse = new();
    private bool _hasPrevious;

    public bool LearnsWhileVisible => false;

    public void Observe(Mat frame, Mat personMask) { }

    public void Render(Mat frame, Mat personMask, Mat scene, bool fullyHidden)
    {
        Cv2.Resize(frame, _frameSmall, _smallSize, 0, 0, InterpolationFlags.Area);
        Cv2.Resize(personMask, _maskSmall, _smallSize, 0, 0, InterpolationFlags.Area);
        Cv2.Threshold(_maskSmall, _maskSmall, MaskThreshold, 255, ThresholdTypes.Binary);
        _maskSmall.ConvertTo(_mask8, MatType.CV_8UC1);
        Cv2.Dilate(_mask8, _mask8, _kernel);

        Cv2.Inpaint(_frameSmall, _mask8, _filledSmall, InpaintRadius, InpaintTypes.Telea);

        if (_hasPrevious)
            Cv2.AddWeighted(_previous, TemporalSmoothing, _filledSmall, 1 - TemporalSmoothing, 0, _filledSmall);
        _filledSmall.CopyTo(_previous);
        _hasPrevious = true;

        Cv2.Resize(_filledSmall, _filled, frame.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_mask8, _blendMask8, frame.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.GaussianBlur(_blendMask8, _blendMask8, new Size(0, 0), 6);
        _blendMask8.ConvertTo(_weights, MatType.CV_32F, 1.0 / 255);
        _weights.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);

        Cv2.BlendLinear(_filled, frame, _weights, _inverse, scene);
    }

    public void Reset() => _hasPrevious = false;

    public void Dispose()
    {
        _kernel.Dispose();
        _frameSmall.Dispose();
        _maskSmall.Dispose();
        _mask8.Dispose();
        _filledSmall.Dispose();
        _previous.Dispose();
        _filled.Dispose();
        _blendMask8.Dispose();
        _weights.Dispose();
        _inverse.Dispose();
    }
}