using Palitra.Core;

namespace Palitra.Core.Tests;

internal static class TestImages
{
    public static readonly Bgra Red = new(0, 0, 255, 255);
    public static readonly Bgra Blue = new(255, 0, 0, 255);
    public static readonly Bgra White = new(255, 255, 255, 255);
    public static readonly Bgra Black = new(0, 0, 0, 255);

    public static void Fill(Surface s, Bgra color)
    {
        for (int y = 0; y < s.Height; y++) s.Row(y).Fill(color);
    }

    /// <summary>A surface where every pixel is different, so moved pixels are noticed.</summary>
    public static void Pattern(Surface s)
    {
        for (int y = 0; y < s.Height; y++)
            for (int x = 0; x < s.Width; x++)
                s[x, y] = new Bgra((byte)x, (byte)y, (byte)(x * 7 + y * 13), 255);
    }

    public static Bgra[] Pixels(Surface s)
    {
        var all = new Bgra[s.Width * s.Height];
        for (int y = 0; y < s.Height; y++) s.Row(y).CopyTo(all.AsSpan(y * s.Width));
        return all;
    }

    public static void Paint(Document d, int x, int y, Bgra color)
    {
        using var edit = d.BeginEdit("Paint");
        edit.Touch(new RectI(x, y, 1, 1));
        edit.Target[x, y] = color;
        edit.Commit();
    }
}
