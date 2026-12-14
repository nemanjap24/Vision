// TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
// Stan: eksperyment z ruchomą kamerą (pamięć tła + śledzenie ruchu); daje artefakty na gładkich ścianach i przy słabym świetle.
// Plik jest zakomentowany w całości – żeby wrócić do prac, usuń znaczniki /* i */.
/*
using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Concealment;

public sealed class LearnedBackgroundConcealment : IConcealment
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MarginX = W / 4;
    private const int MarginY = H / 4;
    private const int TrackScale = 2;
    private const int FillScale = 4;

    private const float PersonThreshold = 0.1f;
    private const int LearnMargin = 31;
    private const int HideMargin = 15;
    private const double EdgeSoftness = 5;
    private const int RingWidth = 25;
    private const double GainSmoothing = 0.8;

    private const int LearnAfterFrames = 15;

    private const int MaxCorners = 300;
    private const int MinInliers = 20;
    private const double RansacThreshold = 3.0;
    private const double StillPixels = 1.0;
    private const double RekeyPixels = 40;
    private const double MaxScaleChange = 0.15;

    private static readonly Size Full = new(W, H);
    private static readonly Size Canvas = new(W + 2 * MarginX, H + 2 * MarginY);
    private static readonly Size Track = new(W / TrackScale, H / TrackScale);
    private static readonly Size Fill = new(W / FillScale, H / FillScale);
    private static readonly Rect CenterRoi = new(MarginX, MarginY, W, H);

    private readonly Mat _learnKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(LearnMargin * 2 + 1, LearnMargin * 2 + 1));
    private readonly Mat _hideKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(HideMargin * 2 + 1, HideMargin * 2 + 1));
    private readonly Mat _fillKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(3, 3));

    private readonly Mat _canvas = new(Canvas.Height, Canvas.Width, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _canvasKnown = new(Canvas.Height, Canvas.Width, MatType.CV_8UC1, Scalar.All(0));

    private double[] _toCanvas = Translation(MarginX, MarginY);

    private readonly Mat _personF = new();
    private readonly Mat _person8 = new();
    private readonly Mat _learnBlock = new();
    private readonly Mat _learnMask = new();
    private readonly Mat _frameOnCanvas = new();
    private readonly Mat _maskOnCanvas = new();
    private readonly Mat _plate = new();
    private readonly Mat _known = new();
    private readonly Mat _trackColor = new();
    private readonly Mat _gray = new();
    private readonly Mat _streak = new(H, W, MatType.CV_8UC1, Scalar.All(0));
    private readonly Mat _blockTrack = new();
    private readonly Mat _featureMask = new();

    private readonly Mat _keyGray = new();
    private Point2f[] _keyPoints = [];
    private double[] _keyToCanvas = Translation(MarginX, MarginY);

    private readonly Mat _hide = new();
    private readonly Mat _unknown = new();
    private readonly Mat _holes = new();
    private readonly Mat _composed = new();
    private readonly Mat _composedSmall = new();
    private readonly Mat _holesSmall = new();
    private readonly Mat _filledSmall = new();
    private readonly Mat _filled = new();
    private readonly Mat _soft8 = new();
    private readonly Mat _weights = new();
    private readonly Mat _inverse = new();

    private readonly Mat _erodeKernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(5, 5));
    private readonly Mat _ringKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(RingWidth * 2 + 1, RingWidth * 2 + 1));
    private readonly Mat _ring = new();
    private readonly Mat _plateSmall = new();
    private readonly Mat _plateGray = new();
    private readonly Mat _knownSmall = new();
    private readonly Mat _eccMask = new();
    private double[] _keyToCurrent = Translation(0, 0);
    private Scalar _gain = Scalar.All(1);

    private bool _hasKey;

    public bool LearnsWhileVisible => true;

    public void Observe(Mat frame, Mat personMask)
    {
        Cv2.Threshold(personMask, _personF, PersonThreshold, 255, ThresholdTypes.Binary);
        _personF.ConvertTo(_person8, MatType.CV_8UC1);
        Cv2.Dilate(_person8, _learnBlock, _learnKernel);

        Cv2.Resize(frame, _trackColor, Track, 0, 0, InterpolationFlags.Area);
        Cv2.CvtColor(_trackColor, _gray, ColorConversionCodes.BGR2GRAY);
        Cv2.Resize(_learnBlock, _blockTrack, Track, 0, 0, InterpolationFlags.Nearest);

        if (_hasKey)
            FollowCamera();
        else
            SetKeyFrame();

        if (!IsCentered())
            AlignToMemory();

        Cv2.Add(_streak, Scalar.All(1), _streak);
        _streak.SetTo(Scalar.All(0), _learnBlock);
        Cv2.Threshold(_streak, _learnMask, LearnAfterFrames - 1, 255, ThresholdTypes.Binary);
        Cv2.Erode(_learnMask, _learnMask, _erodeKernel);

        if (IsCentered())
        {
            using var canvasRoi = new Mat(_canvas, CenterRoi);
            using var knownRoi = new Mat(_canvasKnown, CenterRoi);
            frame.CopyTo(canvasRoi, _learnMask);
            knownRoi.SetTo(Scalar.All(255), _learnMask);
        }
        else
        {
            using var m = ToMat(_toCanvas);
            Cv2.WarpPerspective(frame, _frameOnCanvas, m, Canvas, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
            Cv2.WarpPerspective(_learnMask, _maskOnCanvas, m, Canvas, InterpolationFlags.Nearest, BorderTypes.Constant, Scalar.All(0));
            Cv2.Erode(_maskOnCanvas, _maskOnCanvas, _erodeKernel);
            _frameOnCanvas.CopyTo(_canvas, _maskOnCanvas);
            _canvasKnown.SetTo(Scalar.All(255), _maskOnCanvas);
        }
    }

    public void Render(Mat frame, Mat personMask, Mat scene, bool fullyHidden)
    {
        Observe(frame, personMask);
        ReadPlate();

        Cv2.Dilate(_person8, _hide, _hideKernel);
        MatchBrightness(frame);
        frame.CopyTo(_composed);
        _plate.CopyTo(_composed, _hide);

        Cv2.BitwiseNot(_known, _unknown);
        Cv2.BitwiseAnd(_hide, _unknown, _holes);
        if (Cv2.CountNonZero(_holes) > 0)
        {
            Cv2.Resize(_composed, _composedSmall, Fill, 0, 0, InterpolationFlags.Area);
            Cv2.Resize(_holes, _holesSmall, Fill, 0, 0, InterpolationFlags.Area);
            Cv2.Threshold(_holesSmall, _holesSmall, 0, 255, ThresholdTypes.Binary);
            Cv2.Dilate(_holesSmall, _holesSmall, _fillKernel);
            Cv2.Inpaint(_composedSmall, _holesSmall, _filledSmall, 5, InpaintTypes.Telea);
            Cv2.Resize(_filledSmall, _filled, Full, 0, 0, InterpolationFlags.Linear);
            _filled.CopyTo(_composed, _holes);
        }

        Cv2.GaussianBlur(_hide, _soft8, new Size(0, 0), EdgeSoftness);
        _soft8.ConvertTo(_weights, MatType.CV_32F, 1.0 / 255);
        _weights.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_composed, frame, _weights, _inverse, scene);
    }

    private void ReadPlate()
    {
        if (IsCentered())
        {
            using var canvasRoi = new Mat(_canvas, CenterRoi);
            using var knownRoi = new Mat(_canvasKnown, CenterRoi);
            canvasRoi.CopyTo(_plate);
            knownRoi.CopyTo(_known);
            return;
        }

        using var m = ToMat(_toCanvas);
        Cv2.WarpPerspective(_canvas, _plate, m, Full, InterpolationFlags.Linear | InterpolationFlags.WarpInverseMap, BorderTypes.Constant, Scalar.All(0));
        Cv2.WarpPerspective(_canvasKnown, _known, m, Full, InterpolationFlags.Nearest | InterpolationFlags.WarpInverseMap, BorderTypes.Constant, Scalar.All(0));
    }

    private void FollowCamera()
    {
        if (_keyPoints.Length < MinInliers)
        {
            SetKeyFrame();
            return;
        }

        Point2f[] next = [];
        Cv2.CalcOpticalFlowPyrLK(_keyGray, _gray, _keyPoints, ref next, out var status, out _);

        var from = new List<Point2f>(_keyPoints.Length);
        var to = new List<Point2f>(_keyPoints.Length);
        var moves = new List<double>(_keyPoints.Length);
        for (int i = 0; i < _keyPoints.Length; i++)
        {
            if (status[i] == 0 || IsOnPerson(next[i])) continue;
            from.Add(new Point2f(_keyPoints[i].X * TrackScale, _keyPoints[i].Y * TrackScale));
            to.Add(new Point2f(next[i].X * TrackScale, next[i].Y * TrackScale));
            moves.Add(Math.Sqrt(Math.Pow(next[i].X - _keyPoints[i].X, 2) + Math.Pow(next[i].Y - _keyPoints[i].Y, 2)) * TrackScale);
        }
        if (from.Count < MinInliers)
        {
            SetKeyFrame();
            return;
        }

        moves.Sort();
        double median = moves[moves.Count / 2];
        if (median < StillPixels)
        {
            _keyToCurrent = Translation(0, 0);
            _toCanvas = _keyToCanvas;
            return;
        }

        using var inliers = new Mat();
        using var affine = Cv2.EstimateAffinePartial2D(InputArray.Create(from), InputArray.Create(to), inliers,
            RobustEstimationAlgorithms.RANSAC, RansacThreshold);

        if (affine.Empty() || Cv2.CountNonZero(inliers) < MinInliers)
        {
            SetKeyFrame();
            return;
        }

        double a = affine.Get<double>(0, 0), b = affine.Get<double>(0, 1), tx = affine.Get<double>(0, 2);
        double c = affine.Get<double>(1, 0), d = affine.Get<double>(1, 1), ty = affine.Get<double>(1, 2);
        double scale = Math.Sqrt(a * a + c * c);
        if (Math.Abs(scale - 1) > MaxScaleChange)
        {
            SetKeyFrame();
            return;
        }

        _keyToCurrent = [a, b, tx, c, d, ty, 0, 0, 1];
        _toCanvas = Multiply(_keyToCanvas, Invert(_keyToCurrent));

        if (median > RekeyPixels)
            SetKeyFrame();
    }

    private void SetKeyFrame()
    {
        _gray.CopyTo(_keyGray);
        _keyToCanvas = _toCanvas;
        _keyToCurrent = Translation(0, 0);
        Cv2.BitwiseNot(_blockTrack, _featureMask);
        _keyPoints = Cv2.GoodFeaturesToTrack(_keyGray, MaxCorners, 0.01, 8, _featureMask, 3, false, 0.04);
        _hasKey = true;
    }

    private bool IsOnPerson(Point2f p)
    {
        int x = (int)p.X, y = (int)p.Y;
        if (x < 0 || y < 0 || x >= Track.Width || y >= Track.Height) return true;
        return _blockTrack.At<byte>(y, x) != 0;
    }

    private void AlignToMemory()
    {
        double[] scaleUp = [TrackScale, 0, 0, 0, TrackScale, 0, 0, 0, 1];
        using (var m = ToMat(Multiply(_toCanvas, scaleUp)))
        {
            Cv2.WarpPerspective(_canvas, _plateSmall, m, Track, InterpolationFlags.Linear | InterpolationFlags.WarpInverseMap, BorderTypes.Constant, Scalar.All(0));
            Cv2.WarpPerspective(_canvasKnown, _knownSmall, m, Track, InterpolationFlags.Nearest | InterpolationFlags.WarpInverseMap, BorderTypes.Constant, Scalar.All(0));
        }

        Cv2.BitwiseNot(_blockTrack, _eccMask);
        Cv2.BitwiseAnd(_eccMask, _knownSmall, _eccMask);
        if (Cv2.CountNonZero(_eccMask) < Track.Width * Track.Height / 5) return;

        Cv2.CvtColor(_plateSmall, _plateGray, ColorConversionCodes.BGR2GRAY);
        using var warp = Mat.Eye(2, 3, MatType.CV_32FC1).ToMat();
        try
        {
            Cv2.FindTransformECC(_gray, _plateGray, warp, MotionTypes.Euclidean,
                new TermCriteria(CriteriaTypes.Count | CriteriaTypes.Eps, 30, 1e-4), _eccMask, 5);
        }
        catch (OpenCVException)
        {
            return;
        }

        double a = warp.Get<float>(0, 0), b = warp.Get<float>(0, 1), tx = warp.Get<float>(0, 2) * TrackScale;
        double c = warp.Get<float>(1, 0), d = warp.Get<float>(1, 1), ty = warp.Get<float>(1, 2) * TrackScale;
        if (Math.Abs(tx) > 30 || Math.Abs(ty) > 30 || Math.Abs(b) > 0.05) return;

        _toCanvas = Multiply(_toCanvas, [a, b, tx, c, d, ty, 0, 0, 1]);
        _keyToCanvas = Multiply(_toCanvas, _keyToCurrent);
    }

    private void MatchBrightness(Mat frame)
    {
        Cv2.Dilate(_hide, _ring, _ringKernel);
        Cv2.Subtract(_ring, _hide, _ring);
        Cv2.BitwiseAnd(_ring, _known, _ring);
        if (Cv2.CountNonZero(_ring) < 2000) return;

        var live = Cv2.Mean(frame, _ring);
        var memory = Cv2.Mean(_plate, _ring);
        static double Ratio(double l, double m) => Math.Clamp(m > 1 ? l / m : 1, 0.6, 1.6);
        var target = new Scalar(Ratio(live.Val0, memory.Val0), Ratio(live.Val1, memory.Val1), Ratio(live.Val2, memory.Val2));
        _gain = new Scalar(
            _gain.Val0 * GainSmoothing + target.Val0 * (1 - GainSmoothing),
            _gain.Val1 * GainSmoothing + target.Val1 * (1 - GainSmoothing),
            _gain.Val2 * GainSmoothing + target.Val2 * (1 - GainSmoothing));
        Cv2.Multiply(_plate, _gain, _plate);
    }

    private bool IsCentered()
    {
        var m = _toCanvas;
        return m[0] == 1 && m[1] == 0 && m[3] == 0 && m[4] == 1 && m[6] == 0 && m[7] == 0 && m[8] == 1
               && m[2] == MarginX && m[5] == MarginY;
    }

    private static double[] Translation(double x, double y) => [1, 0, x, 0, 1, y, 0, 0, 1];

    private static double[] Multiply(double[] a, double[] b)
    {
        var r = new double[9];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                r[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
        return r;
    }

    private static double[] Invert(double[] m)
    {
        double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8];
        double A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
        double det = a * A + b * B + c * C;
        return
        [
            A / det, -(b * i - c * h) / det, (b * f - c * e) / det,
            B / det, (a * i - c * g) / det, -(a * f - c * d) / det,
            C / det, -(a * h - b * g) / det, (a * e - b * d) / det,
        ];
    }

    private static Mat ToMat(double[] m)
    {
        var mat = new Mat(3, 3, MatType.CV_64FC1);
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                mat.Set(r, c, m[r * 3 + c]);
        return mat;
    }

    public void Reset()
    {
        _canvasKnown.SetTo(Scalar.All(0));
        _streak.SetTo(Scalar.All(0));
        _toCanvas = Translation(MarginX, MarginY);
        _keyToCanvas = _toCanvas;
        _keyPoints = [];
        _keyToCurrent = Translation(0, 0);
        _gain = Scalar.All(1);
        _hasKey = false;
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _learnKernel, _hideKernel, _fillKernel, _canvas, _canvasKnown, _personF, _person8,
                                    _learnBlock, _learnMask, _frameOnCanvas, _maskOnCanvas, _plate, _known, _trackColor,
                                    _gray, _streak, _blockTrack, _featureMask, _keyGray, _erodeKernel, _ringKernel, _ring, _plateSmall, _plateGray, _knownSmall, _eccMask, _hide, _unknown, _holes, _composed,
                                    _composedSmall, _holesSmall, _filledSmall, _filled, _soft8, _weights, _inverse })
            mat.Dispose();
    }
}
*/
