namespace Vision.Desktop.Effects.Teleport;

public static class Easing
{
    public static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public static float Out(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float u = 1f - t;
        return 1f - u * u * u;
    }

    public static float Pulse(float t, float center, float width) => MathF.Exp(-MathF.Pow((t - center) / width, 2));
}
