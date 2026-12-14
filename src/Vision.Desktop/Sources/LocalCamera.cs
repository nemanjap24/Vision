using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Sources;

public sealed class LocalCamera : ILocalCamera
{
    private const uint PreferredWidth = 1280;
    private const uint PreferredHeight = 720;
    private const uint MaxWidth = 1920;
    private const double MinFrameRate = 25;

    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private byte[] _buffer = [];

    public event Action<byte[], int, int>? FrameArrived;
    public event Action<string>? Failed;

    public static async Task<IReadOnlyList<CameraInfo>> FindAllAsync()
    {
        var groups = await MediaFrameSourceGroup.FindAllAsync();
        return groups
            .Where(g => g.SourceInfos.Any(i => i.SourceKind == MediaFrameSourceKind.Color))
            .Where(g => !g.DisplayName.Contains("Softcam", StringComparison.OrdinalIgnoreCase))
            .Select(g => new CameraInfo(g.Id, g.DisplayName))
            .ToList();
    }

    public async Task StartAsync(string groupId)
    {
        var group = await MediaFrameSourceGroup.FromIdAsync(groupId)
            ?? throw new InvalidOperationException(Loc.T("Camera.Unavailable"));

        bool exclusive = await TryInitializeAsync(group, MediaCaptureSharingMode.ExclusiveControl);
        if (!exclusive && !await TryInitializeAsync(group, MediaCaptureSharingMode.SharedReadOnly))
            throw new InvalidOperationException(Loc.T("Camera.OpenFailed"));

        var source = _capture!.FrameSources.Values
            .Where(s => s.Info.SourceKind == MediaFrameSourceKind.Color)
            .OrderBy(s => s.Info.MediaStreamType == MediaStreamType.VideoRecord ? 0 : 1)
            .FirstOrDefault() ?? throw new InvalidOperationException(Loc.T("Camera.NoColor"));

        if (exclusive && PickFormat(source.SupportedFormats) is { } format)
            await source.SetFormatAsync(format);

        _reader = await _capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Bgra8);
        _reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
        _reader.FrameArrived += OnFrameArrived;

        var status = await _reader.StartAsync();
        if (status != MediaFrameReaderStartStatus.Success)
            throw new InvalidOperationException(Loc.T("Camera.ReaderFailed", status));
    }

    private async Task<bool> TryInitializeAsync(MediaFrameSourceGroup group, MediaCaptureSharingMode mode)
    {
        var capture = new MediaCapture();
        try
        {
            await capture.InitializeAsync(new MediaCaptureInitializationSettings
            {
                SourceGroup = group,
                SharingMode = mode,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                StreamingCaptureMode = StreamingCaptureMode.Video,
            });
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or COMException)
        {
            capture.Dispose();
            if (ex is UnauthorizedAccessException)
                throw new InvalidOperationException(Loc.T("Camera.AccessDenied"));
            return false;
        }

        capture.Failed += (_, e) => Failed?.Invoke(Describe(e.Code, e.Message));
        _capture = capture;
        return true;
    }

    private static string Describe(uint code, string message) => code switch
    {
        0xC00D3704 or 0xC00DABE5 =>
            Loc.T("Camera.InUse"),
        0xC00DABE4 => Loc.T("Camera.Disconnected"),
        _ => message,
    };

    private static MediaFrameFormat? PickFormat(IReadOnlyList<MediaFrameFormat> formats) =>
        formats
            .Where(f => f.VideoFormat.Width <= MaxWidth && FrameRate(f) >= MinFrameRate)
            .OrderBy(f => Math.Abs((long)f.VideoFormat.Width * f.VideoFormat.Height - (long)PreferredWidth * PreferredHeight))
            .ThenByDescending(FrameRate)
            .FirstOrDefault();

    private static double FrameRate(MediaFrameFormat format) =>
        format.FrameRate.Denominator == 0 ? 0 : (double)format.FrameRate.Numerator / format.FrameRate.Denominator;

    private void OnFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        using var frame = sender.TryAcquireLatestFrame();
        var bitmap = frame?.VideoMediaFrame?.SoftwareBitmap;
        if (bitmap is null) return;

        SoftwareBitmap? converted = null;
        try
        {
            if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8)
            {
                converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8);
                bitmap = converted;
            }

            int size = bitmap.PixelWidth * bitmap.PixelHeight * 4;
            if (_buffer.Length != size)
                _buffer = new byte[size];

            bitmap.CopyToBuffer(_buffer.AsBuffer());
            FrameArrived?.Invoke(_buffer, bitmap.PixelWidth, bitmap.PixelHeight);
        }
        finally
        {
            converted?.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_reader is not null)
        {
            _reader.FrameArrived -= OnFrameArrived;
            await _reader.StopAsync().AsTask().ConfigureAwait(false);
            _reader.Dispose();
            _reader = null;
        }

        _capture?.Dispose();
        _capture = null;
    }
}
