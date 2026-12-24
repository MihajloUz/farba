using System.Globalization;
using System.Text;
using Avalonia.Media;
using Palitra.Core;

namespace Palitra.App;

/// <summary>
/// The colors of the palette strip and their text file: one AARRGGBB per line, ';' starts a
/// comment. Paint.NET palette files have the same form.
/// </summary>
public static class ColorPalette
{
    public const int Columns = 16;
    public const int Count = 96;

    public static Bgra[] Default()
    {
        double[] hues = [0, 25, 48, 62, 90, 120, 150, 170, 190, 215, 245, 265, 290, 330];
        // Saturation, value and opacity of each row: pure, deep, soft, muted, then see-through.
        (double S, double V, byte A)[] rows =
            [(1, 1, 255), (1, .5, 255), (.5, 1, 255), (.5, .5, 255), (1, 1, 128), (1, .5, 128)];
        (byte Level, byte A)[] grays =
            [(0, 255), (64, 255), (255, 255), (128, 255), (160, 255), (48, 255),
             (192, 255), (96, 255), (0, 128), (64, 128), (255, 128), (128, 128)];

        var colors = new Bgra[Count];
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < 2; column++)
            {
                var (level, a) = grays[row * 2 + column];
                colors[row * Columns + column] = new Bgra(level, level, level, a);
            }
            var (s, v, alpha) = rows[row];
            for (var i = 0; i < hues.Length; i++)
            {
                var rgb = new HsvColor(1, hues[i], s, v).ToRgb();
                colors[row * Columns + 2 + i] = new Bgra(rgb.B, rgb.G, rgb.R, alpha);
            }
        }
        return colors;
    }

    public static string Format(IReadOnlyList<Bgra> colors)
    {
        var text = new StringBuilder("; Palette. Each line is a color as AARRGGBB.\n");
        foreach (var c in colors) text.Append($"{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}\n");
        return text.ToString();
    }

    /// <summary>Null when the text is not a palette. Missing places are white, extra colors are dropped.</summary>
    public static Bgra[]? Parse(string text)
    {
        var found = new List<Bgra>();
        foreach (var line in text.Split('\n'))
        {
            var value = line.Split(';')[0].Trim();
            if (value.Length == 0) continue;
            if (value.Length != 8 || !uint.TryParse(value, NumberStyles.HexNumber, null, out var argb)) return null;
            found.Add(new Bgra((byte)argb, (byte)(argb >> 8), (byte)(argb >> 16), (byte)(argb >> 24)));
        }
        if (found.Count == 0) return null;
        while (found.Count < Count) found.Add(new Bgra(255, 255, 255, 255));
        return [.. found.Take(Count)];
    }
}
