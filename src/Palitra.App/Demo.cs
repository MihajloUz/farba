using Palitra.Core;

namespace Palitra.App;

/// <summary>A sample picture with layers and history, for screenshots while files cannot be opened.</summary>
internal static class Demo
{
    private const int Width = 800, Height = 600;

    public static Document Create()
    {
        var document = new Document(Width, Height, [new Layer("Background", Paint((u, v) =>
            u + v < .28 ? default : Rgb(215 + 35 * v, 170 + 50 * v, 150 - 40 * v)))]);
        document.AddLayer("Sun", Paint((u, v) =>
            Math.Sqrt(Math.Pow((u - .7) * Width / Height, 2) + Math.Pow(v - .36, 2)) < .14
                ? Rgb(248, 176, 90) : default), 0, 0);
        document.AddLayer("Hills", Paint((u, v) =>
            v > .87 + .04 * Math.Sin(u * 11) ? Rgb(58, 46, 44)
            : v > .74 + .07 * Math.Sin(u * 5 + 2) ? Rgb(98, 72, 62)
            : v > .62 + .09 * Math.Sin(u * 7) ? Rgb(140, 106, 92)
            : default), 0, 0);
        document.MarkSaved();
        return document;
    }

    private static Bgra Rgb(double r, double g, double b) => new((byte)b, (byte)g, (byte)r, 255);

    private static Surface Paint(Func<double, double, Bgra> color)
    {
        var surface = new Surface(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            var row = surface.Row(y);
            for (var x = 0; x < Width; x++) row[x] = color((double)x / Width, (double)y / Height);
        }
        return surface;
    }
}
