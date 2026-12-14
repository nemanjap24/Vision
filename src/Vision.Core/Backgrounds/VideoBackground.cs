using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using OpenCvSharp;
using Vision.Desktop.Video;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Backgrounds;

public sealed class VideoBackground : IBackgroundSource
{
    private readonly VideoCapture _capture;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _playback;
    private volatile byte[]? _current;

    public VideoBackground(string path)
    {
        _capture = new VideoCapture(path);
        if (!_capture.IsOpened())
        {
            _capture.Dispose();
            throw new InvalidDataException(Loc.T("Backgrounds.VideoOpenFailed", Path.GetFileName(path)));
        }

        _playback = Task.Run(() => Play(_cts.Token));
    }

    public byte[]? CurrentFrame => _current;

    private void Play(CancellationToken ct)
    {
        double fps = _capture.Fps is >= 1 and <= 60 ? _capture.Fps : 30;
        var interval = TimeSpan.FromSeconds(1 / fps);

        var buffers = new[] { new byte[OutputFormat.BufferSize], new byte[OutputFormat.BufferSize], new byte[OutputFormat.BufferSize] };
        int next = 0, failures = 0;

        using var frame = new Mat();
        using var fitted = new Mat();
        var clock = Stopwatch.StartNew();
        var due = TimeSpan.Zero;

        while (!ct.IsCancellationRequested)
        {
            if (!_capture.Read(frame) || frame.Empty())
            {
                if (++failures > 2) break;
                _capture.Set(VideoCaptureProperties.PosFrames, 0);
                continue;
            }
            failures = 0;

            ImageFit.Cover(frame, fitted, OutputFormat.Width, OutputFormat.Height);
            var buffer = buffers[next];
            next = (next + 1) % buffers.Length;
            Marshal.Copy(fitted.Data, buffer, 0, buffer.Length);
            _current = buffer;

            due += interval;
            var wait = due - clock.Elapsed;
            if (wait > TimeSpan.Zero)
                ct.WaitHandle.WaitOne(wait);
            else if (wait < -interval * 5)
                due = clock.Elapsed;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _playback.Wait(TimeSpan.FromSeconds(1));
        _capture.Dispose();
        _cts.Dispose();
    }
}