using OpenCvSharp;

using Vision.Desktop.Effects.Teleport.Leaves;
using Vision.Desktop.Localization;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class LeafSwirlTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.2;
    private const int LeafCount = 130;
    private const float SpawnUntil = 0.25f;
    private const float HideFrom = 0.3f;
    private const float HideLength = 0.1f;
    private const float ScatterFrom = 0.35f;
    private const float FadeOutFrom = 0.75f;
    private const float TimeScale = 1.2f;

    private readonly ProceduralLeafSprites _sprites = new();
    private readonly Random _random = new();
    private readonly List<(Leaf Leaf, float Depth)> _order = [];
    private Leaf[] _leaves = [];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "leaves";
    public string Name => Loc.T("Style.Leaves");
    public string Glyph => "🍃";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            Spawn();
            _needsMeasure = false;
            _ready = true;
        }

        float hide = Easing.Smooth((frame.Progress - HideFrom) / HideLength);
        if (hide > 0)
            Cv2.Multiply(weights, Scalar.All(1 - hide), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float scatter = Math.Max(0f, p - ScatterFrom);
        float fadeOut = 1f - Easing.Smooth((p - FadeOutFrom) / (1f - FadeOutFrom));

        _order.Clear();
        foreach (var leaf in _leaves)
        {
            if (p < leaf.Start) continue;
            float t = (p - leaf.Start) * TimeScale;
            _order.Add((leaf, MathF.Sin(leaf.Angle + leaf.Orbit * t)));
        }
        _order.Sort((a, b) => a.Depth.CompareTo(b.Depth));

        foreach (var (leaf, depth) in _order)
        {
            float t = (p - leaf.Start) * TimeScale;
            float angle = leaf.Angle + leaf.Orbit * t;
            float radius = leaf.Radius * _bounds.Width * (1f + scatter * 3f * leaf.Outward / 700f);
            float x = _bounds.CenterX + radius * MathF.Cos(angle);
            float y = _bounds.Top + _bounds.Height * leaf.Height - scatter * leaf.Rise * TimeScale;
            float opacity = Math.Min(1f, (p - leaf.Start) / 0.05f) * fadeOut;
            var sprite = _sprites.Sprites[leaf.Variant];

            SpriteBlender.Draw(output, sprite.Color, sprite.Alpha, new Point2f(x, y), leaf.Size * (1f + 0.3f * depth), leaf.Spin * t, opacity);
        }
    }

    private void Spawn()
    {
        _leaves = new Leaf[LeafCount];
        for (int i = 0; i < LeafCount; i++)
        {
            _leaves[i] = new Leaf(
                Next(0f, MathF.Tau),
                Next(0.05f, 0.95f),
                Next(0.45f, 0.75f),
                Next(5f, 8f),
                Next(0f, SpawnUntil),
                Next(40f, 70f),
                Next(-600f, 600f),
                _random.Next(_sprites.Sprites.Count),
                Next(500f, 900f),
                Next(150f, 400f));
        }
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose() => _sprites.Dispose();

    private readonly record struct Leaf(
        float Angle, float Height, float Radius, float Orbit, float Start, float Size, float Spin, int Variant, float Outward, float Rise);
}
