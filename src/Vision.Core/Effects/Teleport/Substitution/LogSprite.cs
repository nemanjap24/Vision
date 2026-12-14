using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport.Substitution;

public sealed class LogSprite : IDisposable
{
    private const int Width = 420;
    private const int Height = 150;
    private const int Left = 40;
    private const int Right = Width - 50;
    private const int Middle = Height / 2;
    private const int Radius = Height / 2 - 10;
    private const int BarkLines = 14;

    private static readonly Scalar BarkDark = new(18, 32, 52);
    private static readonly Scalar Branch = new(30, 55, 85);
    private static readonly Scalar Wood = new(120, 175, 215);
    private static readonly Scalar Rings = new(80, 125, 165);
    private static readonly Scalar Rim = new(25, 45, 70);

    public LogSprite()
    {
        using var mask = new Mat(Height, Width, MatType.CV_8UC1, Scalar.All(0));
        var ink = Scalar.All(255);
        var capAxes = new Size((int)(Radius * 0.45), Radius);
        Point[] branch = [new(200, Middle - Radius + 4), new(225, Middle - Radius - 28), new(245, Middle - Radius - 24), new(232, Middle - Radius + 6)];

        Cv2.Rectangle(mask, new Point(Left, Middle - Radius), new Point(Right, Middle + Radius), ink, -1);
        Cv2.Ellipse(mask, new Point(Left, Middle), capAxes, 0, 0, 360, ink, -1, LineTypes.AntiAlias);
        Cv2.Ellipse(mask, new Point(Right, Middle), capAxes, 0, 0, 360, ink, -1, LineTypes.AntiAlias);
        Cv2.FillPoly(mask, new[] { branch }, ink, LineTypes.AntiAlias);

        Alpha = new Mat();
        mask.ConvertTo(Alpha, MatType.CV_32F, 1.0 / 255);

        Color = new Mat(Height, Width, MatType.CV_8UC3);
        for (int y = 0; y < Height; y++)
        {
            double d = Math.Min(1.0, Math.Abs(y - Middle) / (double)Radius);
            double k = 1 - 0.55 * d * d;
            using var row = Color.Row(y);
            row.SetTo(new Scalar(40 * k + 12, 75 * k + 18, 118 * k + 22));
        }

        var random = new Random(2);
        for (int i = 0; i < BarkLines; i++)
        {
            int y = Middle + random.Next(-Radius + 8, Radius - 8);
            int start = random.Next(Left, Right - 120);
            int end = start + random.Next(60, 200);
            Cv2.Line(Color, new Point(start, y), new Point(end, y + random.Next(-4, 5)), BarkDark, random.Next(1, 4), LineTypes.AntiAlias);
        }

        Cv2.FillPoly(Color, new[] { branch }, Branch, LineTypes.AntiAlias);
        Cv2.Ellipse(Color, new Point(Right, Middle), capAxes, 0, 0, 360, Wood, -1, LineTypes.AntiAlias);
        for (int ring = 1; ring < 5; ring++)
        {
            var axes = new Size(capAxes.Width * ring / 5, capAxes.Height * ring / 5);
            Cv2.Ellipse(Color, new Point(Right, Middle), axes, 0, 0, 360, Rings, 2, LineTypes.AntiAlias);
        }
        Cv2.Ellipse(Color, new Point(Right, Middle), capAxes, 0, 0, 360, Rim, 3, LineTypes.AntiAlias);
    }

    public Mat Color { get; }
    public Mat Alpha { get; }

    public void Dispose()
    {
        Color.Dispose();
        Alpha.Dispose();
    }
}
