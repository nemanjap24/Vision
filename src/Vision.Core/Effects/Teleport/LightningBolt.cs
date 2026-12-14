using OpenCvSharp;

namespace Vision.Desktop.Effects.Teleport;

public static class LightningBolt
{
    public static void Draw(Mat layer, Point2f from, Point2f to, Random random, float displacement, int depth,
        Scalar color, int thickness, Scalar? core = null)
    {
        var segments = new List<(Point2f From, Point2f To)>();
        Split(from, to, random, displacement, depth, segments);

        foreach (var (a, b) in segments)
            Cv2.Line(layer, P(a), P(b), color, thickness, LineTypes.AntiAlias);

        if (core is { } coreColor)
            foreach (var (a, b) in segments)
                Cv2.Line(layer, P(a), P(b), coreColor, 1, LineTypes.AntiAlias);
    }

    private static void Split(Point2f from, Point2f to, Random random, float displacement, int depth, List<(Point2f, Point2f)> segments)
    {
        if (depth == 0)
        {
            segments.Add((from, to));
            return;
        }

        var middle = new Point2f(
            (from.X + to.X) / 2 + Gaussian(random) * displacement,
            (from.Y + to.Y) / 2 + Gaussian(random) * displacement * 0.3f);

        Split(from, middle, random, displacement / 2, depth - 1, segments);
        Split(middle, to, random, displacement / 2, depth - 1, segments);

        if (depth > 2 && random.NextDouble() < 0.3)
        {
            double angle = Math.Atan2(to.Y - from.Y, to.X - from.X) + (random.NextDouble() * 1.6 - 0.8);
            float length = MathF.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y)) * 0.5f;
            var branch = new Point2f(middle.X + length * (float)Math.Cos(angle), middle.Y + length * (float)Math.Sin(angle));
            Split(middle, branch, random, displacement / 2, depth - 2, segments);
        }
    }

    private static float Gaussian(Random random)
    {
        double u1 = 1.0 - random.NextDouble(), u2 = random.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2));
    }

    private static Point P(Point2f p) => new((int)p.X, (int)p.Y);
}
