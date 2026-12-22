using Palitra.Core;

namespace Palitra.App;

/// <summary>A sample picture for screenshots while files cannot be opened yet.</summary>
internal static class Demo
{
    public static void Paint(Document document)
    {
        var surface = document.Layers[0].Surface;
        double w = document.Width, h = document.Height;
        for (var y = 0; y < document.Height; y++)
        {
            var row = surface.Row(y);
            for (var x = 0; x < document.Width; x++)
            {
                double u = x / w, v = y / h;
                var sky = new Bgra((byte)(150 - 40 * v), (byte)(170 + 50 * v), (byte)(215 + 35 * v), 255);
                if (Math.Sqrt(Math.Pow((u - .7) * w / h, 2) + Math.Pow(v - .36, 2)) < .14) sky = new(90, 176, 248, 255);
                if (v > .62 + .09 * Math.Sin(u * 7)) sky = new(92, 106, 140, 255);
                if (v > .74 + .07 * Math.Sin(u * 5 + 2)) sky = new(62, 72, 98, 255);
                if (v > .87 + .04 * Math.Sin(u * 11)) sky = new(44, 46, 58, 255);
                // A transparent corner shows the checkerboard.
                row[x] = u + v < .28 ? default : sky;
            }
        }
    }
}
