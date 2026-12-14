using OpenCvSharp;

namespace Vision.Desktop.Effects;

public interface IConcealment : IDisposable
{
    bool LearnsWhileVisible { get; }

    void Observe(Mat frame, Mat personMask);

    void Render(Mat frame, Mat personMask, Mat scene, bool fullyHidden);

    void Reset();
}
