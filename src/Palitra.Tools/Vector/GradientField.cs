using System.Numerics;
using Palitra.Core;
using Vectors = System.Numerics.Vector;

namespace Palitra.Tools.Vector;

/// <summary>
/// Where along a gradient each pixel of the image lies. Works on several pixels at once, so
/// that a large canvas follows the pointer.
/// </summary>
internal readonly struct GradientField
{
    public const int Steps = 1024;

    private static readonly Vector<float> Counting = Vectors.ConvertToSingle(Vector<int>.Indices);

    private readonly GradientShape _shape;
    private readonly GradientRepeat _repeat;
    private readonly float _x, _y, _ux, _uy;

    public GradientField(
        GradientShape shape, GradientRepeat repeat, (double X, double Y) start, (double X, double Y) end)
    {
        (_shape, _repeat, _x, _y) = (shape, repeat, (float)start.X, (float)start.Y);
        double dx = end.X - start.X, dy = end.Y - start.Y;
        double squared = Math.Max(dx * dx + dy * dy, 1e-9);
        // Scaled so that the end lies at distance 1 along the first axis.
        (_ux, _uy) = ((float)(dx / squared), (float)(dy / squared));
    }

    /// <summary>The ramp entry of each pixel centre in a row, starting at column x.</summary>
    public void Row(int y, int x, Span<int> places)
    {
        var py = new Vector<float>(y + 0.5f - _y);
        var px = Counting + new Vector<float>(x + 0.5f - _x);
        var step = new Vector<float>(Vector<float>.Count);
        int i = 0;
        for (; i + Vector<float>.Count <= places.Length; i += Vector<float>.Count, px += step)
            Places(px, py).CopyTo(places[i..]);
        if (i == places.Length) return;
        var last = Places(px, py);
        for (int lane = 0; i < places.Length; i++, lane++) places[i] = last[lane];
    }

    private Vector<int> Places(Vector<float> px, Vector<float> py)
    {
        var along = px * _ux + py * _uy;
        var across = py * _ux - px * _uy;
        // Mirrored, the colors go there and back every two steps, so a full turn must
        // cover two for the ends to meet.
        float winding = _repeat == GradientRepeat.Mirror ? 2 : 1;
        var t = _shape switch
        {
            GradientShape.Linear => along,
            GradientShape.Reflected => Vectors.Abs(along),
            GradientShape.Diamond => Vectors.Abs(along) + Vectors.Abs(across),
            GradientShape.Radial => Vectors.SquareRoot(along * along + across * across),
            GradientShape.Conical => Vectors.Abs(Angle(across, along)) * (1 / MathF.PI),
            GradientShape.Spiral => Vectors.SquareRoot(along * along + across * across) + Turn(across, along) * winding,
            _ => Vectors.SquareRoot(along * along + across * across) + Turn(-across, along) * winding,
        };
        // A conical sweep never leaves the ramp, and wrapping would turn its very end
        // back into its start.
        var repeat = _shape == GradientShape.Conical ? GradientRepeat.None : _repeat;
        t = repeat switch
        {
            GradientRepeat.Wrap => t - Vectors.Floor(t),
            GradientRepeat.Mirror =>
                Vector<float>.One - Vectors.Abs(t - Vectors.Floor(t * 0.5f) * 2f - Vector<float>.One),
            _ => Vectors.Min(Vectors.Max(t, Vector<float>.Zero), Vector<float>.One),
        };
        return Vectors.ConvertToInt32(t * (Steps - 1) + new Vector<float>(0.5f));
    }

    /// <summary>The angle as a fraction of a full turn, from 0 up to 1.</summary>
    private static Vector<float> Turn(Vector<float> across, Vector<float> along)
    {
        var turn = Angle(across, along) * (0.5f / MathF.PI);
        return Vectors.ConditionalSelect(Vectors.LessThan(turn, Vector<float>.Zero), turn + Vector<float>.One, turn);
    }

    /// <summary>Atan2 from a polynomial, within 0.001 degrees.</summary>
    private static Vector<float> Angle(Vector<float> y, Vector<float> x)
    {
        var ax = Vectors.Abs(x);
        var ay = Vectors.Abs(y);
        var z = Vectors.Min(ax, ay) / Vectors.Max(Vectors.Max(ax, ay), new Vector<float>(1e-30f));
        var z2 = z * z;
        var angle = z * (new Vector<float>(0.99997726f) + z2 * (new Vector<float>(-0.33262347f)
            + z2 * (new Vector<float>(0.19354346f) + z2 * (new Vector<float>(-0.11643287f)
            + z2 * (new Vector<float>(0.05265332f) + z2 * -0.01172120f)))));
        angle = Vectors.ConditionalSelect(Vectors.GreaterThan(ay, ax), new Vector<float>(MathF.PI / 2) - angle, angle);
        angle = Vectors.ConditionalSelect(Vectors.LessThan(x, Vector<float>.Zero), new Vector<float>(MathF.PI) - angle, angle);
        return Vectors.ConditionalSelect(Vectors.LessThan(y, Vector<float>.Zero), -angle, angle);
    }
}
