using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Vision.Desktop.Imaging;
using Vision.Desktop.Services;
using Vision.Desktop.Sources;
using Vision.Desktop.Video;
using Vision.Desktop.VirtualCam;
using Vision.Protocol;

namespace Vision.Desktop.Platform;

public sealed class WindowsPlatform : IPlatform
{
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;

    public IReadOnlyList<int> FramePorts { get; } = [Ports.Frames];

    public bool RetryVirtualCamera => false;

    public IFilePickerService FilePicker { get; } = new FilePickerService();

    public IStartupService Startup { get; } = new StartupService();

    public void Post(Action action) => _dispatcher.BeginInvoke(action);

    public IPreviewSurface CreatePreview() => new BitmapPreview();

    public object CreateImage(byte[] png) => JpegDecoder.Decode(png);

    public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => LocalCamera.FindAllAsync();

    public ILocalCamera CreateCamera() => new LocalCamera();

    public IVirtualCamera CreateVirtualCamera()
    {
        try
        {
            return new SoftcamCamera();
        }
        catch (DllNotFoundException ex)
        {
            throw new VirtualCameraMissingException(ex.Message, ex);
        }
    }

    private sealed class BitmapPreview : IPreviewSurface
    {
        private readonly WriteableBitmap _bitmap = new(OutputFormat.Width, OutputFormat.Height, 96, 96, PixelFormats.Bgr24, null);

        public object Image => _bitmap;

        public object Write(byte[] bgr)
        {
            _bitmap.WritePixels(new Int32Rect(0, 0, OutputFormat.Width, OutputFormat.Height), bgr, OutputFormat.Stride, 0);
            return _bitmap;
        }
    }
}
