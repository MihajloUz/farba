using Palitra.Core;

namespace Palitra.Tools.Effects;

/// <summary>How values change around a pixel, for the effects that show edges.</summary>
internal static class Relief
{
    /// <summary>
    /// The Sobel operator on the 3x3 square around a pixel: the change to the right and down,
    /// each in value per pixel. Colors count times their alpha, so hidden ones have no say.
    /// </summary>
    public static (float X, float Y) Slope(Surface s, int x, int y, Func<Bgra, float> value)
    {
        int left = Math.Max(x - 1, 0), right = Math.Min(x + 1, s.Width - 1);
        var above = s.Row(Math.Max(y - 1, 0));
        var level = s.Row(y);
        var below = s.Row(Math.Min(y + 1, s.Height - 1));
        float At(Bgra p) => value(p) * p.A / 255f;

        float a = At(above[left]), b = At(above[x]), c = At(above[right]);
        float d = At(level[left]), f = At(level[right]);
        float g = At(below[left]), h = At(below[x]), i = At(below[right]);
        return ((c + 2 * f + i - a - 2 * d - g) / 8, (g + 2 * h + i - a - 2 * b - c) / 8);
    }
}
