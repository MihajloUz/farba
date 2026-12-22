using Palitra.Core;

namespace Palitra.Tools.Adjustments;

/// <summary>How many pixels have each value, per channel.</summary>
public sealed class Histogram
{
    public int[] Red { get; } = new int[256];
    public int[] Green { get; } = new int[256];
    public int[] Blue { get; } = new int[256];
    public int[] Luminosity { get; } = new int[256];

    internal void Add(Bgra pixel)
    {
        Red[pixel.R]++;
        Green[pixel.G]++;
        Blue[pixel.B]++;
        Luminosity[ColorMath.Luma(pixel)]++;
    }
}
