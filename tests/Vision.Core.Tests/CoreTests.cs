using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Resources;

using OpenCvSharp;

using Vision.Desktop;
using Vision.Desktop.Backgrounds;
using Vision.Desktop.Effects.Concealment;
using Vision.Desktop.Effects.Teleport;
using Vision.Desktop.Localization;
using Vision.Desktop.Networking;
using Vision.Desktop.Segmentation;
using Vision.Desktop.Video;
using Vision.Protocol.Frames;

namespace Vision.Core.Tests;

public class CoreTests
{
    public static TheoryData<string> StyleIds()
    {
        var data = new TheoryData<string>();
        foreach (var style in TeleportStyleCatalog.CreateAll())
        {
            data.Add(style.Id);
            style.Dispose();
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(StyleIds))]
    public void Teleport_style_hides_the_person_and_brings_them_back(string id)
    {
        using var teleport = new TeleportEffect(TeleportStyleCatalog.CreateAll());
        teleport.Style = teleport.Styles.First(s => s.Id == id);
        using var compositor = new BackgroundCompositor(new BackgroundMatter(AppPaths.MattingModel, useGpu: false), new InpaintConcealment());
        compositor.ReplaceBackground(new PlainBackground());

        foreach (var (during, after) in new[]
        {
            (TeleportEffect.State.Vanishing, TeleportEffect.State.Gone),
            (TeleportEffect.State.Appearing, TeleportEffect.State.Visible),
        })
        {
            teleport.Toggle();
            Assert.Equal(during, teleport.Current);
            for (int i = 0; teleport.Current == during; i++)
            {
                Assert.True(i < 2000, "the animation never finished");
                compositor.Apply(GrayFrame(), teleport);
            }
            Assert.Equal(after, teleport.Current);
        }
    }

    [Fact]
    public void Background_replaces_an_empty_scene()
    {
        using var teleport = new TeleportEffect(TeleportStyleCatalog.CreateAll());
        using var compositor = new BackgroundCompositor(new BackgroundMatter(AppPaths.MattingModel, useGpu: false), new InpaintConcealment());
        compositor.ReplaceBackground(new PlainBackground());

        var frame = GrayFrame();
        compositor.Apply(frame, teleport);

        using var result = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, frame);
        Assert.InRange(Cv2.Mean(result).Val1, 180, 220);
    }

    [Fact]
    public void Gpu_mask_matches_the_cpu_mask()
    {
        using var cpu = new BackgroundMatter(AppPaths.MattingModel, useGpu: false);
        using var gpu = new BackgroundMatter(AppPaths.MattingModel, useGpu: true);
        if (OperatingSystem.IsMacOS())
            Assert.Equal("GPU", gpu.Provider);

        var picture = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
        new Random(1).NextBytes(picture);
        for (int i = 0; i < 5; i++)
        {
            var expected = cpu.Process(picture);
            var actual = gpu.Process(picture);
            Assert.True(expected.Zip(actual).Max(p => Math.Abs(p.First - p.Second)) <= 5);
        }

        // Starting over must work as well.
        gpu.ResetState();
        gpu.Process(picture);
    }

    [Fact]
    public async Task Video_background_plays()
    {
        var file = Path.Combine(Path.GetTempPath(), $"vision-{Guid.NewGuid():N}.mp4");
        try
        {
            using (var writer = new VideoWriter(file, FourCC.MP4V, 30, new Size(320, 180)))
            using (var picture = new Mat(180, 320, MatType.CV_8UC3, new Scalar(200, 200, 200)))
            {
                Assert.True(writer.IsOpened());
                for (int i = 0; i < 10; i++)
                    writer.Write(picture);
            }

            using var background = new VideoBackground(file);
            // Longer than the clip, so it also has to loop.
            await Task.Delay(1000);
            Assert.NotNull(background.CurrentFrame);
            Assert.InRange(background.CurrentFrame[0], 180, 220);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task Receiver_falls_back_to_a_free_port_and_receives_frames()
    {
        using var blocker = new TcpListener(IPAddress.Any, 0);
        blocker.Start();
        int taken = ((IPEndPoint)blocker.LocalEndpoint).Port;

        using var receiver = new FrameReceiver([taken, 0]);
        var received = new TaskCompletionSource<(byte[] Data, int Rotation)>();
        receiver.FrameReceived += (data, rotation) => received.TrySetResult((data, rotation));
        receiver.Start();
        Assert.NotEqual(taken, receiver.Port);

        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, receiver.Port);
        await FrameWriter.WriteFrameAsync(client.GetStream(), 0, new byte[] { 1, 2, 3 }, 90);

        var frame = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal([1, 2, 3], frame.Data);
        Assert.Equal(90, frame.Rotation);
    }

    [Fact]
    public void Every_language_has_all_texts()
    {
        var resources = new ResourceManager("Vision.Desktop.Localization.Strings", typeof(Loc).Assembly);
        var expected = Keys(CultureInfo.InvariantCulture);
        Assert.Contains("VirtualCam.Missing.Mac", expected);

        foreach (var language in Loc.Languages.Where(l => l.Code != Loc.English))
            Assert.Equal(expected, Keys(CultureInfo.GetCultureInfo(language.Code)));

        string[] Keys(CultureInfo culture) => resources.GetResourceSet(culture, true, false)!
            .Cast<System.Collections.DictionaryEntry>().Select(e => (string)e.Key).Order(StringComparer.Ordinal).ToArray();
    }

    private static byte[] GrayFrame()
    {
        var frame = new byte[OutputFormat.BufferSize];
        Array.Fill(frame, (byte)90);
        return frame;
    }

    private sealed class PlainBackground : IBackgroundSource
    {
        public PlainBackground()
        {
            CurrentFrame = new byte[OutputFormat.BufferSize];
            Array.Fill(CurrentFrame, (byte)200);
        }

        public byte[]? CurrentFrame { get; }

        public void Dispose() { }
    }
}
