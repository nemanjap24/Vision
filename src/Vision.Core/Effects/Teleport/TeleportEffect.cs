using System.Diagnostics;

using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport;

public sealed class TeleportEffect(IReadOnlyList<ITeleportStyle> styles) : IDisposable
{
    public enum State { Visible, Vanishing, Gone, Appearing }

    private readonly Lock _lock = new();
    private ITeleportStyle _selected = styles[0];
    private ITeleportStyle _active = styles[0];
    private State _state = State.Visible;
    private double _progress;
    private long _lastTick = Stopwatch.GetTimestamp();

    public IReadOnlyList<ITeleportStyle> Styles => styles;

    public ITeleportStyle Style
    {
        get { lock (_lock) return _selected; }
        set { lock (_lock) _selected = value; }
    }

    public State Current
    {
        get { lock (_lock) return _state; }
    }

    public void Toggle()
    {
        lock (_lock)
        {
            if (_state is not (State.Visible or State.Gone)) return;

            bool appearing = _state == State.Gone;
            _active = _selected;
            _active.Begin(appearing);
            _state = appearing ? State.Appearing : State.Vanishing;
            _progress = 0;
        }
    }

    public void Reset()
    {
        lock (_lock) (_state, _progress) = (State.Visible, 0.0);
    }

    public TeleportFrame Advance()
    {
        lock (_lock)
        {
            var now = Stopwatch.GetTimestamp();
            var elapsed = Math.Min(Stopwatch.GetElapsedTime(_lastTick, now).TotalSeconds, 0.1);
            _lastTick = now;

            if (_state is State.Vanishing or State.Appearing)
            {
                _progress += elapsed / _active.DurationSeconds;
                if (_progress >= 1)
                {
                    _progress = 1;
                    _state = _state == State.Vanishing ? State.Gone : State.Visible;
                }
            }

            return _state switch
            {
                State.Visible => TeleportFrame.None,
                State.Gone => TeleportFrame.Hidden,
                State.Vanishing => TeleportFrame.Vanishing((float)_progress),
                _ => TeleportFrame.Appearing(1f - (float)_progress),
            };
        }
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame) => ActiveStyle.Transform(person, weights, frame);

    public void Overlay(Mat output, in TeleportFrame frame) => ActiveStyle.Overlay(output, frame);

    private ITeleportStyle ActiveStyle
    {
        get { lock (_lock) return _active; }
    }

    public void Dispose()
    {
        foreach (var style in styles)
            style.Dispose();
    }
}
