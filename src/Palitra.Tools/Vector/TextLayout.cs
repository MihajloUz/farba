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
    /// <summary>An accent with no combined letter, placed by hand from the letter's origin.</summary>
    public readonly record struct Mark(string Text, float X, float Y);

    /// <summary>One visible character, with the text to draw for it.</summary>
    public readonly record struct Cluster(
        int Start, string Text, SKFont Font, float X, float Width, IReadOnlyList<Mark> Marks);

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

    private readonly Dictionary<SKTypeface, SKFont> _fonts = [];
    private readonly FontCache _faces;
    private readonly SKFontStyle _style;
    private readonly ToolContext _context;

    public List<Line> Lines { get; } = [];
    public float LineHeight { get; }
    public float Ascent { get; }
    public SKFont Font { get; }

    public TextLayout(ToolContext context, FontCache faces, string text, double anchorX, double anchorY)
    {
        _context = context;
        _faces = faces;
        _style = new SKFontStyle(
            context.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal,
            context.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        Font = FontFor(faces.Chosen(context.FontFamily, _style));

        var metrics = Font.Metrics;
        Ascent = -metrics.Ascent;
        LineHeight = Math.Max(1, metrics.Descent - metrics.Ascent + metrics.Leading);

        float top = (float)anchorY - LineHeight / 2;
        int start = 0;
        foreach (var content in text.Split('\n'))
        {
            var parts = new List<(int, string, SKFont, float, IReadOnlyList<Mark>)>();
            float width = 0;
            var elements = StringInfo.GetTextElementEnumerator(content);
            while (elements.MoveNext())
            {
                string element = elements.GetTextElement();
                var font = FontWith(element);
                string drawn = Drawable(element, font);
                var (letters, marks) = Accented(drawn, font);
                float advance = font.MeasureText(letters);
                parts.Add((start + elements.ElementIndex, letters, font, advance, marks));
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
            foreach (var (at, element, font, advance, marks) in parts)
            {
                line.Clusters.Add(new Cluster(at, element, font, x, advance, marks));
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

    private SKFont FontWith(string element)
    {
        foreach (var rune in element.EnumerateRunes())
        {
            // Joiners and variation selectors have no glyph of their own.
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Format or UnicodeCategory.NonSpacingMark) continue;
            if (Font.ContainsGlyph(rune.Value)) continue;
            var other = _faces.Fallback(rune.Value, _style);
            if (other is not null) return FontFor(other);
        }
        return Font;
    }

    /// <summary>
    /// The part of a visible character that can be drawn without text shaping. A skin tone
    /// after an emoji would come out as a square of its own, and a joiner or style selector
    /// the font lacks as an empty box, so those are left off.
    /// </summary>
    private static string Drawable(string element, SKFont font)
    {
        var kept = new StringBuilder();
        foreach (var rune in element.EnumerateRunes())
        {
            if (kept.Length > 0 && rune.Value is >= 0x1F3FB and <= 0x1F3FF) continue;
            bool selector = rune.Value is >= 0xFE00 and <= 0xFE0F or 0x200D;
            if (!selector || font.ContainsGlyph(rune.Value)) kept.Append(rune.ToString());
        }
        return kept.ToString();
    }

    /// <summary>
    /// Splits the accents off a letter and places each over or under its middle. Drawn as
    /// plain text they keep the position meant for a narrower, lower letter.
    /// </summary>
    private static (string Letters, IReadOnlyList<Mark> Marks) Accented(string drawn, SKFont font)
    {
        // Only the accents of Latin, Greek and Cyrillic; other scripts place marks their own way.
        static bool IsAccent(char c) => c is >= '\u0300' and <= '\u036F';

        int first = 1;
        while (first < drawn.Length && !IsAccent(drawn[first])) first++;
        if (first >= drawn.Length || !drawn.AsSpan(first).ToArray().All(IsAccent)) return (drawn, []);

        string letters = drawn[..first];
        font.MeasureText(letters, out var body);
        float gap = Math.Max(1, font.Size / 24);
        float top = body.Top, bottom = body.Bottom;
        var marks = new List<Mark>();
        foreach (char accent in drawn.AsSpan(first))
        {
            string text = accent.ToString();
            font.MeasureText(text, out var shape);
            float x = body.MidX - shape.MidX, y = 0;
            // Above the baseline by more than it reaches below: an accent over the letter.
            if (shape.MidY < -font.Size / 4)
            {
                y = Math.Min(0, top - gap - shape.Bottom);
                top = shape.Top + y;
            }
            else if (shape.MidY > 0)
            {
                y = Math.Max(0, bottom + gap - shape.Top);
                bottom = shape.Bottom + y;
            }
            marks.Add(new Mark(text, x, y));
        }
        return (letters, marks);
    }

    private SKFont FontFor(SKTypeface typeface)
    {
        if (_fonts.TryGetValue(typeface, out var font)) return font;
        font = new SKFont(typeface, (float)Math.Clamp(_context.FontSize, 1, 2000))
        {
            Edging = _context.Antialias ? SKFontEdging.Antialias : SKFontEdging.Alias,
            // Fonts without their own bold or italic get a drawn one.
            Embolden = _context.Bold && typeface.FontStyle.Weight < (int)SKFontStyleWeight.SemiBold,
            SkewX = _context.Italic && typeface.FontStyle.Slant == SKFontStyleSlant.Upright ? -0.2f : 0,
        };
        _fonts.Add(typeface, font);
        return font;
    }
}
