using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

using OpenCvSharp;

using Vision.Desktop.Platform;
using Vision.Desktop.Services;
using Vision.Desktop.Sources;
using Vision.Desktop.Video;
using Vision.Desktop.VirtualCam;

namespace Vision.Mac.Platform;

public sealed class MacPlatform(TopLevel window) : IPlatform
{
    // 5000 is taken by AirPlay Receiver on most Macs and 5001 is the discovery port.
    // The phone learns the port from the discovery reply; 0 lets the system choose.
    public IReadOnlyList<int> FramePorts { get; } = [5002, 5003, 0];

    public bool RetryVirtualCamera => true;

    public IFilePickerService FilePicker { get; } = new StoragePicker(window);

    public IStartupService Startup { get; } = new LoginItemService();

    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public IPreviewSurface CreatePreview() => new BitmapPreview();

    public object CreateImage(byte[] png)
    {
        using var stream = new MemoryStream(png);
        return new Bitmap(stream);
    }

    public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => Task.Run(MacCamera.FindAll);

    public ILocalCamera CreateCamera() => new MacCamera();

    public IVirtualCamera CreateVirtualCamera() => new ObsVirtualCamera();

    /// <summary>Alternates two bitmaps, because Avalonia redraws an image when its source changes.</summary>
    private sealed class BitmapPreview : IPreviewSurface
    {
        private readonly WriteableBitmap[] _bitmaps = [Create(), Create()];
        private int _current;

        public object Image => _bitmaps[_current];

        public object Write(byte[] bgr)
        {
            _current ^= 1;
            using (var target = _bitmaps[_current].Lock())
            using (var source = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, bgr))
            using (var pixels = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC4, target.Address, target.RowBytes))
                Cv2.CvtColor(source, pixels, ColorConversionCodes.BGR2BGRA);
            return Image;
        }

        private static WriteableBitmap Create() => new(
            new PixelSize(OutputFormat.Width, OutputFormat.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
    }

    private sealed class StoragePicker(TopLevel window) : IFilePickerService
    {
        public async Task<string?> PickFileAsync(string title, string filterName, IReadOnlyList<string> patterns)
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                FileTypeFilter = [new FilePickerFileType(filterName) { Patterns = patterns }],
            });
            return files.Count > 0 ? files[0].TryGetLocalPath() : null;
        }
    }

    private sealed unsafe class LoginItemService : IStartupService
    {
        public bool IsEnabled => NativeMethods.vm_login_item_enabled() != 0;

        public void SetEnabled(bool enabled)
        {
            byte* error = NativeMethods.vm_login_item_set(enabled ? 1 : 0);
            if (error is null) return;

            var message = Marshal.PtrToStringUTF8((nint)error);
            NativeMemory.Free(error);
            throw new IOException(message);
        }
    }
}
