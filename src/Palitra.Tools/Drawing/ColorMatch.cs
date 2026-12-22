using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Whether a pixel is within tolerance of a color. Tolerance is a percentage of the full
/// channel range. Premultiplied comparison makes fully transparent pixels match each other;
/// straight compares the stored values.
/// </summary>
internal readonly struct ColorMatch
{
    private readonly Bgra _seed;
    private readonly int _limit, _seedWeight;
    private readonly bool _straight;

    public ColorMatch(Bgra seed, int tolerance, ToleranceAlpha alpha)
    {
        _seed = seed;
        // Both sides are scaled by 255.
        _limit = Math.Clamp(tolerance, 0, 100) * 255 * 255 / 100;
        _straight = alpha == ToleranceAlpha.Straight;
        _seedWeight = _straight ? 255 : seed.A;
    }

    public bool Matches(Bgra p)
    {
        int weight = _straight ? 255 : p.A;
        return Math.Abs(p.A - _seed.A) * 255 <= _limit
            && Math.Abs(p.B * weight - _seed.B * _seedWeight) <= _limit
            && Math.Abs(p.G * weight - _seed.G * _seedWeight) <= _limit
            && Math.Abs(p.R * weight - _seed.R * _seedWeight) <= _limit;
    }
}
