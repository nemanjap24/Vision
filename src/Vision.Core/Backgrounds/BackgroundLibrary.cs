using System.IO;

using OpenCvSharp;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Backgrounds;

public static class BackgroundLibrary
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".bmp"];
    private static readonly string[] VideoExtensions = [".mp4", ".mov", ".avi", ".mkv", ".webm"];
    private const int ThumbnailWidth = 192;

    public static IReadOnlyList<string> FilePatterns { get; } =
        ImageExtensions.Concat(VideoExtensions).Select(e => "*" + e).ToList();

    public static List<BackgroundItem> Load(Func<byte[], object> createImage)
    {
        var items = new List<BackgroundItem> { BackgroundItem.None };
        items.AddRange(FromFolder(AppPaths.BuiltInBackgrounds, userAdded: false, createImage));
        items.AddRange(FromFolder(AppPaths.UserBackgrounds, userAdded: true, createImage));
        return items;
    }

    public static BackgroundItem Import(string sourcePath, Func<byte[], object> createImage)
    {
        Directory.CreateDirectory(AppPaths.UserBackgrounds);

        var name = Path.GetFileNameWithoutExtension(sourcePath);
        var extension = Path.GetExtension(sourcePath);
        var target = Path.Combine(AppPaths.UserBackgrounds, name + extension);
        for (int n = 1; File.Exists(target); n++)
            target = Path.Combine(AppPaths.UserBackgrounds, $"{name} ({n}){extension}");

        File.Copy(sourcePath, target);
        return Create(target, userAdded: true, createImage);
    }

    private static IEnumerable<BackgroundItem> FromFolder(string folder, bool userAdded, Func<byte[], object> createImage)
    {
        if (!Directory.Exists(folder)) yield break;

        foreach (var file in Directory.EnumerateFiles(folder).Where(IsSupported).Order())
        {
            BackgroundItem? item;
            try
            {
                item = Create(file, userAdded, createImage);
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or OpenCVException)
            {
                continue;
            }
            yield return item;
        }
    }

    private static bool IsSupported(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return ImageExtensions.Contains(extension) || VideoExtensions.Contains(extension);
    }

    private static bool IsVideo(string path) =>
        VideoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    private static BackgroundItem Create(string file, bool userAdded, Func<byte[], object> createImage) => new()
    {
        Name = Path.GetFileNameWithoutExtension(file),
        FilePath = file,
        IsVideo = IsVideo(file),
        IsUserAdded = userAdded,
        Thumbnail = ThumbnailPng(file) is { } png ? createImage(png) : null,
    };

    private static byte[]? ThumbnailPng(string file)
    {
        using var frame = new Mat();
        if (IsVideo(file))
        {
            using var capture = new VideoCapture(file);
            if (!capture.IsOpened() || !capture.Read(frame))
                return null;
        }
        else
        {
            using var image = Cv2.ImDecode(File.ReadAllBytes(file), ImreadModes.Color);
            image.CopyTo(frame);
        }

        if (frame.Empty())
            return null;

        using var small = new Mat();
        int height = Math.Max(1, (int)(ThumbnailWidth * (double)frame.Height / frame.Width));
        Cv2.Resize(frame, small, new Size(ThumbnailWidth, height), 0, 0, InterpolationFlags.Area);
        Cv2.ImEncode(".png", small, out var png);
        return png;
    }
}
