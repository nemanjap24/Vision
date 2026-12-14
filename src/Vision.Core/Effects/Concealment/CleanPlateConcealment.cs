// TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
// Stan: działa przy nieruchomej kamerze (zdjęcie pustej sceny, skrót Z); do dopracowania przejście i cienie.
// Plik jest zakomentowany w całości – żeby wrócić do prac, usuń znaczniki /* i */.
/*
using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Concealment;

public sealed class CleanPlateConcealment : IConcealment
{
    private const float PersonThreshold = 0.1f;
    private const int HideMargin = 15;
    private const double EdgeSoftness = 5;
    private const double GainSmoothing = 0.8;

    private const int Scale = 4;
    private const int NearRadius = 300;
    private const double DiffThreshold = 22;

    private readonly InpaintConcealment _fallback = new();
    private readonly Mat _hideKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(HideMargin * 2 + 1, HideMargin * 2 + 1));
    private readonly Mat _nearKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(NearRadius / Scale * 2 + 1, NearRadius / Scale * 2 + 1));
    private readonly Mat _openKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(3, 3));
    private readonly Mat _closeKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(7, 7));
    private readonly Size _small = new(OutputFormat.Width / Scale, OutputFormat.Height / Scale);
    private readonly Mat _photoSmall = new();
    private readonly Mat _adjustedSmall = new();
    private readonly Mat _frameSmall = new();
    private readonly Mat _personSmall = new();
    private readonly Mat _near = new();
    private readonly Mat _far = new();
    private readonly Mat _diff = new();
    private readonly Mat _diffGray = new();
    private readonly Mat _changed = new();
    private readonly Mat _changedFull = new();
    private readonly Mat _photo = new();
    private readonly Mat _adjusted = new();
    private readonly Mat _personF = new();
    private readonly Mat _hide = new();
    private readonly Mat _soft8 = new();
    private readonly Mat _weights = new();
    private readonly Mat _inverse = new();
    private Scalar _gain = Scalar.All(1);
    private volatile bool _capturePending;
    private volatile bool _hasPhoto;

    public event Action? Captured;

    public bool HasPhoto => _hasPhoto;

    public void RequestCapture() => _capturePending = true;

    public bool LearnsWhileVisible => _capturePending;

    public void Observe(Mat frame, Mat personMask) => CaptureIfRequested(frame);

    public void Render(Mat frame, Mat personMask, Mat scene, bool fullyHidden)
    {
        CaptureIfRequested(frame);

        if (!_hasPhoto || _photo.Size() != frame.Size())
        {
            _fallback.Render(frame, personMask, scene, fullyHidden);
            return;
        }

        if (fullyHidden)
        {
            Cv2.Multiply(_photo, _gain, scene);
            return;
        }

        Cv2.Threshold(personMask, _personF, PersonThreshold, 255, ThresholdTypes.Binary);
        _personF.ConvertTo(_hide, MatType.CV_8UC1);
        Cv2.Dilate(_hide, _hide, _hideKernel);

        Cv2.Resize(frame, _frameSmall, _small, 0, 0, InterpolationFlags.Area);
        Cv2.Resize(_hide, _personSmall, _small, 0, 0, InterpolationFlags.Area);
        Cv2.Threshold(_personSmall, _personSmall, 0, 255, ThresholdTypes.Binary);
        Cv2.Dilate(_personSmall, _near, _nearKernel);

        MatchBrightness();
        HideChangesNearPerson();

        Cv2.GaussianBlur(_hide, _soft8, new Size(0, 0), EdgeSoftness);
        _soft8.ConvertTo(_weights, MatType.CV_32F, 1.0 / 255);
        _weights.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_adjusted, frame, _weights, _inverse, scene);
    }

    private void CaptureIfRequested(Mat frame)
    {
        if (!_capturePending) return;
        frame.CopyTo(_photo);
        Cv2.Resize(_photo, _photoSmall, _small, 0, 0, InterpolationFlags.Area);
        _gain = Scalar.All(1);
        _hasPhoto = true;
        _capturePending = false;
        Captured?.Invoke();
    }

    private void MatchBrightness()
    {
        Cv2.BitwiseNot(_near, _far);
        if (_changed.Size() == _far.Size())
        {
            Cv2.BitwiseNot(_changed, _diffGray);
            Cv2.BitwiseAnd(_far, _diffGray, _far);
        }
        if (Cv2.CountNonZero(_far) >= _small.Width * _small.Height / 10)
        {
            var live = Cv2.Mean(_frameSmall, _far);
            var photo = Cv2.Mean(_photoSmall, _far);
            static double Ratio(double l, double p) => Math.Clamp(p > 1 ? l / p : 1, 0.6, 1.6);
            _gain = new Scalar(
                _gain.Val0 * GainSmoothing + Ratio(live.Val0, photo.Val0) * (1 - GainSmoothing),
                _gain.Val1 * GainSmoothing + Ratio(live.Val1, photo.Val1) * (1 - GainSmoothing),
                _gain.Val2 * GainSmoothing + Ratio(live.Val2, photo.Val2) * (1 - GainSmoothing));
        }

        Cv2.Multiply(_photo, _gain, _adjusted);
        Cv2.Multiply(_photoSmall, _gain, _adjustedSmall);
    }

    private void HideChangesNearPerson()
    {
        Cv2.Absdiff(_frameSmall, _adjustedSmall, _diff);
        Cv2.CvtColor(_diff, _diffGray, ColorConversionCodes.BGR2GRAY);
        Cv2.Threshold(_diffGray, _changed, DiffThreshold, 255, ThresholdTypes.Binary);
        Cv2.MorphologyEx(_changed, _changed, MorphTypes.Open, _openKernel);
        Cv2.MorphologyEx(_changed, _changed, MorphTypes.Close, _closeKernel);
        Cv2.BitwiseAnd(_changed, _near, _changed);

        Cv2.Resize(_changed, _changedFull, _hide.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Max(_hide, _changedFull, _hide);
    }

    public void Reset()
    {
        _gain = Scalar.All(1);
        _fallback.Reset();
    }

    public void Dispose()
    {
        _fallback.Dispose();
        foreach (var mat in new[] { _hideKernel, _nearKernel, _openKernel, _closeKernel, _photo, _adjusted, _personF, _hide, _soft8, _weights, _inverse,
                                    _photoSmall, _adjustedSmall, _frameSmall, _personSmall, _near, _far, _diff, _diffGray, _changed, _changedFull })
            mat.Dispose();
    }
}
*/
