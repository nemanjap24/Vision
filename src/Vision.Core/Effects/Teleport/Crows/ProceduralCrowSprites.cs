using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport.Crows;

public sealed class ProceduralCrowSprites : ICrowSprites
{
    private const int Width = 200;
    private const int Height = 165;
    private const int FrameCount = 8;
    private const int Dy = 10;
    private const float Span = 72f;
    private const float Chord = 40f;

    private static readonly Point2f Root = new(112, 72 + Dy);
    private static readonly Scalar Gloss = new(62, 42, 38);
    private static readonly Scalar Shadow = new(14, 12, 14);
    private static readonly Scalar EyeColor = new(20, 20, 200);

    private static readonly (float U, float C)[] Tips = [(1.06f, 0.04f), (1.04f, 0.2f), (0.99f, 0.36f), (0.92f, 0.52f), (0.84f, 0.68f)];
    private static readonly (float U, float C)[] Outline = BuildOutline();

    private readonly List<CrowSprite> _frames = [];

    public ProceduralCrowSprites()
    {
        for (int i = 0; i < FrameCount; i++)
            _frames.Add(Draw((float)Math.Sin(2 * Math.PI * i / FrameCount)));
    }

    public IReadOnlyList<CrowSprite> Frames => _frames;

    private static CrowSprite Draw(float lift)
    {
        using var mask = new Mat(Height, Width, MatType.CV_8UC1, Scalar.All(0));
        var ink = Scalar.All(255);

        DrawWing(mask, lift * 0.8f, new Point2f(10, -3), ink);

        Fill(mask, ink, (66, 76), (30, 66), (22, 74), (26, 80), (22, 88), (30, 92), (66, 84));
        Cv2.Ellipse(mask, new RotatedRect(new Point2f(98, 80 + Dy), new Size2f(84, 32), -10), ink, -1, LineTypes.AntiAlias);
        Cv2.Ellipse(mask, new RotatedRect(new Point2f(116, 80 + Dy), new Size2f(42, 28), -20), ink, -1, LineTypes.AntiAlias);
        Cv2.Circle(mask, new Point(132, 68 + Dy), 13, ink, -1, LineTypes.AntiAlias);
        Fill(mask, ink, (140, 61), (156, 64), (166, 70), (158, 72), (140, 75));
        Fill(mask, ink, (104, 92), (110, 104), (114, 104), (110, 92));

        DrawWing(mask, lift, new Point2f(0, 0), ink);

        var alpha = new Mat();
        mask.ConvertTo(alpha, MatType.CV_32F, 1.0 / 255);

        var color = new Mat(Height, Width, MatType.CV_8UC3);
        for (int y = 0; y < Height; y++)
        {
            double t = Math.Clamp((y - 40 - Dy) / 70.0, 0, 1);
            using var line = color.Row(y);
            line.SetTo(new Scalar(
                Gloss.Val0 + (Shadow.Val0 - Gloss.Val0) * t,
                Gloss.Val1 + (Shadow.Val1 - Gloss.Val1) * t,
                Gloss.Val2 + (Shadow.Val2 - Gloss.Val2) * t));
        }
        Cv2.Circle(color, new Point(136, 65 + Dy), 3, EyeColor, -1, LineTypes.AntiAlias);

        return new CrowSprite(color, alpha);
    }

    private static void DrawWing(Mat mask, float lift, Point2f offset, Scalar ink)
    {
        var span = new Point2f(-0.28f * Span, -lift * Span);
        var chord = new Point2f(-Chord, 0.12f * Chord);

        var polygon = Outline
            .Select(p => new Point(
                (int)MathF.Round(Root.X + offset.X + span.X * p.U + chord.X * p.C),
                (int)MathF.Round(Root.Y + offset.Y + span.Y * p.U + chord.Y * p.C)))
            .ToArray();

        Cv2.FillPoly(mask, new[] { polygon }, ink, LineTypes.AntiAlias);
    }

    private static (float U, float C)[] BuildOutline()
    {
        var points = new List<(float U, float C)> { (0f, 0f), (0.4f, -0.06f), (0.75f, -0.02f) };
        for (int i = 0; i < Tips.Length; i++)
        {
            points.Add(Tips[i]);
            if (i < Tips.Length - 1)
                points.Add((MathF.Min(Tips[i].U, Tips[i + 1].U) - 0.2f, (Tips[i].C + Tips[i + 1].C) / 2));
        }
        points.AddRange([(0.62f, 0.86f), (0.5f, 0.98f), (0.36f, 0.92f), (0.22f, 1.02f), (0f, 0.95f)]);
        return points.ToArray();
    }

    private static void Fill(Mat mask, Scalar ink, params (int X, int Y)[] points) =>
        Cv2.FillPoly(mask, new[] { points.Select(p => new Point(p.X, p.Y + Dy)).ToArray() }, ink, LineTypes.AntiAlias);

    public void Dispose()
    {
        foreach (var frame in _frames)
            frame.Dispose();
    }
}
