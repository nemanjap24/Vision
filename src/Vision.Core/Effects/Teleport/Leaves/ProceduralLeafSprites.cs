using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport.Leaves;

public sealed class ProceduralLeafSprites : IDisposable
{
    private const int Width = 80;
    private const int Height = 40;
    private const int Middle = Height / 2;
    private const int OutlinePoints = 12;

    private static readonly Scalar[] Greens = [new(40, 150, 60), new(30, 120, 45), new(60, 170, 90), new(40, 140, 110)];

    private readonly List<Sprite> _sprites = [];

    public ProceduralLeafSprites()
    {
        foreach (var green in Greens)
            _sprites.Add(Draw(green));
    }

    public IReadOnlyList<Sprite> Sprites => _sprites;

    private static Sprite Draw(Scalar green)
    {
        var outline = new List<Point> { new(4, Middle) };
        for (int i = 0; i < OutlinePoints; i++)
        {
            double u = i / (double)(OutlinePoints - 1);
            outline.Add(new Point((int)(4 + 72 * u), (int)(Middle - 17 * Math.Pow(Math.Sin(Math.PI * u), 0.8))));
        }
        for (int i = OutlinePoints - 1; i >= 0; i--)
        {
            double u = i / (double)(OutlinePoints - 1);
            outline.Add(new Point((int)(4 + 72 * u), (int)(Middle + 17 * Math.Pow(Math.Sin(Math.PI * u), 0.8))));
        }

        using var mask = new Mat(Height, Width, MatType.CV_8UC1, Scalar.All(0));
        Cv2.FillPoly(mask, new[] { outline.ToArray() }, Scalar.All(255), LineTypes.AntiAlias);
        var alpha = new Mat();
        mask.ConvertTo(alpha, MatType.CV_32F, 1.0 / 255);

        var color = new Mat(Height, Width, MatType.CV_8UC3, green);
        var rib = new Scalar(green.Val0 * 0.6, green.Val1 * 0.6, green.Val2 * 0.6);
        var vein = new Scalar(green.Val0 * 0.7, green.Val1 * 0.7, green.Val2 * 0.7);
        Cv2.Line(color, new Point(2, Middle), new Point(76, Middle), rib, 2, LineTypes.AntiAlias);
        for (int i = 0; i < 4; i++)
        {
            int x = (int)(4 + 72 * (0.2 + 0.2 * i));
            Cv2.Line(color, new Point(x, Middle), new Point(x + 10, Middle - 12), vein, 1, LineTypes.AntiAlias);
            Cv2.Line(color, new Point(x, Middle), new Point(x + 10, Middle + 12), vein, 1, LineTypes.AntiAlias);
        }

        return new Sprite(color, alpha);
    }

    public void Dispose()
    {
        foreach (var sprite in _sprites)
            sprite.Dispose();
    }
}
