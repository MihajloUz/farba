using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class ColorMath
{
    /// <summary>Perceived brightness with the ITU-R BT.601 weights.</summary>
    public static byte Luma(Bgra p) => (byte)((299 * p.R + 587 * p.G + 114 * p.B + 500) / 1000);

    public static byte ToByte(double value) => (byte)Math.Clamp(Math.Floor(value + 0.5), 0, 255);

    /// <summary>A table of one channel's results for every input value.</summary>
    public static byte[] Table(Func<int, double> map)
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++) table[i] = ToByte(map(i));
        return table;
    }

    /// <summary>Looks each color channel up in its table. Alpha is kept.</summary>
    public static RowTransform Lookup(byte[] red, byte[] green, byte[] blue) => (source, result) =>
    {
        for (int i = 0; i < source.Length; i++)
        {
            var p = source[i];
            result[i] = new Bgra(blue[p.B], green[p.G], red[p.R], p.A);
        }
    };

    public static RowTransform Lookup(byte[] all) => Lookup(all, all, all);

    /// <summary>Applies a function to every pixel.</summary>
    public static RowTransform PerPixel(Func<Bgra, Bgra> map) => (source, result) =>
    {
        for (int i = 0; i < source.Length; i++) result[i] = map(source[i]);
    };
}
