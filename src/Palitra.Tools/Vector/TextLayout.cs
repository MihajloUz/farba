using System.Globalization;
using System.Text;
using Palitra.Core;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>
/// Where every character of a block of text goes. Characters the chosen font lacks are taken
/// from another installed font.
/// </summary>
internal sealed class TextLayout : IDisposable
{
    /// <summary>One visible character, with the text to draw for it.</summary>
    public readonly record struct Cluster(int Start, string Text, SKFont Font, float X, float Width);

    public sealed class Line
    {
        public required int Start;
        public required int End;
        public required float Left, Top, Width;
        public readonly List<Cluster> Clusters = [];

        /// <summary>The x coordinate of the caret at a position within this line.</summary>
        public float XOf(int position)
        {
            foreach (var c in Clusters)
                if (c.Start >= position)
                    return c.X;
            return Left + Width;
        }

        /// <summary>The position between characters closest to x.</summary>
        public int PositionAt(double x)
        {
            foreach (var c in Clusters)
                if (x < c.X + c.Width / 2)
                    return c.Start;
            return End;
        }
    }

    private readonly Dictionary<string, SKFont> _fonts = [];
    private readonly SKFontStyle _style;
    private readonly ToolContext _context;

    public List<Line> Lines { get; } = [];
    public float LineHeight { get; }
    public float Ascent { get; }
    public SKFont Font { get; }

    public TextLayout(ToolContext context, string text, double anchorX, double anchorY)
    {
        _context = context;
        _style = new SKFontStyle(
            context.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal,
            context.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        Font = FontFor(Typeface(context.FontFamily));

        var metrics = Font.Metrics;
        Ascent = -metrics.Ascent;
        LineHeight = Math.Max(1, metrics.Descent - metrics.Ascent + metrics.Leading);

        float top = (float)anchorY - LineHeight / 2;
        int start = 0;
        foreach (var content in text.Split('\n'))
        {
            var parts = new List<(int, string, SKFont, float)>();
            float width = 0;
            var elements = StringInfo.GetTextElementEnumerator(content);
            while (elements.MoveNext())
            {
                string element = elements.GetTextElement();
                var font = FontWith(element);
                string drawn = Drawable(element, font);
                float advance = font.MeasureText(drawn);
                parts.Add((start + elements.ElementIndex, drawn, font, advance));
                width += advance;
            }

            float left = (float)anchorX - context.TextAlign switch
            {
                TextAlign.Center => width / 2,
                TextAlign.Right => width,
                _ => 0,
            };
            var line = new Line { Start = start, End = start + content.Length, Left = left, Top = top, Width = width };
            float x = left;
            foreach (var (at, element, font, advance) in parts)
            {
                line.Clusters.Add(new Cluster(at, element, font, x, advance));
                x += advance;
            }
            Lines.Add(line);
            start += content.Length + 1;
            top += LineHeight;
        }
    }

    public Line LineOf(int position) => Lines.Last(l => l.Start <= position);

    public Line LineAt(double y) =>
        Lines[(int)Math.Clamp((y - Lines[0].Top) / LineHeight, 0, Lines.Count - 1)];

    public void Dispose()
    {
        foreach (var font in _fonts.Values) font.Dispose();
    }

    /// <summary>The named family, or the system default when it is not installed.</summary>
    private SKTypeface Typeface(string family)
    {
        bool installed = family.Length > 0
            && TextTool.FontFamilies.Contains(family, StringComparer.OrdinalIgnoreCase);
        return SKTypeface.FromFamilyName(installed ? family : null, _style) ?? SKTypeface.Default;
    }

    private SKFont FontWith(string element)
    {
        foreach (var rune in element.EnumerateRunes())
        {
            // Joiners and variation selectors have no glyph of their own.
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Format or UnicodeCategory.NonSpacingMark) continue;
            if (Font.ContainsGlyph(rune.Value)) continue;
            var other = SKFontManager.Default.MatchCharacter(null, _style, null, rune.Value);
            if (other is not null) return FontFor(other);
        }
        return Font;
    }

    /// <summary>
    /// The part of a visible character the font can show. Without text shaping a skin tone or
    /// style selector the font lacks would come out as an empty box, so it is left off.
    /// </summary>
    private static string Drawable(string element, SKFont font)
    {
        var kept = new StringBuilder();
        foreach (var rune in element.EnumerateRunes())
        {
            bool modifier = rune.Value is >= 0x1F3FB and <= 0x1F3FF or >= 0xFE00 and <= 0xFE0F or 0x200D;
            if (!modifier || font.ContainsGlyph(rune.Value)) kept.Append(rune.ToString());
        }
        return kept.ToString();
    }

    private SKFont FontFor(SKTypeface typeface)
    {
        string key = $"{typeface.FamilyName}/{typeface.FontStyle.Weight}/{typeface.FontStyle.Slant}";
        if (_fonts.TryGetValue(key, out var font)) return font;
        font = new SKFont(typeface, (float)Math.Clamp(_context.FontSize, 1, 2000))
        {
            Edging = _context.Antialias ? SKFontEdging.Antialias : SKFontEdging.Alias,
            // Fonts without their own bold or italic get a drawn one.
            Embolden = _context.Bold && typeface.FontStyle.Weight < (int)SKFontStyleWeight.SemiBold,
            SkewX = _context.Italic && typeface.FontStyle.Slant == SKFontStyleSlant.Upright ? -0.2f : 0,
        };
        _fonts.Add(key, font);
        return font;
    }
}
