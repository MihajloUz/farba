using Palitra.Core;
using Palitra.Tools.Drawing;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>
/// Click to place text, then type. The text stays editable, movable and restylable until
/// <see cref="Finish"/>.
/// </summary>
public sealed class TextTool(ToolContext context) : ITextTool
{
    // Screen pixels.
    private const double Reach = 8;
    private const double HandleOffset = 16;

    private sealed class Block
    {
        public required bool Secondary;
        public double X, Y;
        public readonly TextBuffer Buffer = new();
        public TextLayout? Layout;
        /// <summary>The column Up and Down try to stay in.</summary>
        public float? Column;
        public required LiveRaster Raster;
    }

    private readonly FontCache _fonts = new();
    private Block? _block;
    private (double X, double Y, double FromX, double FromY)? _moving;
    private bool _selecting;

    public static IReadOnlyList<string> FontFamilies { get; } =
        [.. SKFontManager.Default.FontFamilies.Distinct().Order(StringComparer.CurrentCultureIgnoreCase)];

    internal int FontSearches => _fonts.Searches;
    internal int TextScans => _block?.Buffer.Scans ?? 0;

    public string Id => "text";
    public bool IsEditing => _block is not null;
    public bool HasLiveEdit => IsEditing;
    public string SelectedText => _block?.Buffer.Selected ?? "";

    public ToolOverlay? Overlay
    {
        get
        {
            if (_block is not { Layout: { } layout } block) return null;
            var buffer = block.Buffer;
            var line = layout.LineOf(buffer.Caret);
            float x = line.XOf(buffer.Caret);

            var highlights = new List<OverlayRect>();
            foreach (var l in layout.Lines)
            {
                int from = Math.Max(l.Start, buffer.SelectionStart), to = Math.Min(l.End, buffer.SelectionEnd);
                if (from < to)
                    highlights.Add(new OverlayRect(l.XOf(from), l.Top, l.XOf(to) - l.XOf(from), layout.LineHeight));
            }

            var handle = Handle(layout);
            return new ToolOverlay([], [new ToolHandle(handle.X, handle.Y, HandleKind.Move)])
            {
                Caret = ((x, line.Top), (x, line.Top + layout.LineHeight)),
                Highlights = highlights,
            };
        }
    }

    public void PointerDown(ToolInput input)
    {
        if (_block is { Layout: { } layout } block)
        {
            double screen = context.ImagePixelsPerScreenPixel;
            var handle = Handle(layout);
            if (Math.Abs(input.X - handle.X) <= Reach * screen && Math.Abs(input.Y - handle.Y) <= Reach * screen)
            {
                _moving = (input.X, input.Y, block.X, block.Y);
                return;
            }
            if (Inside(layout, input, Reach * screen))
            {
                _selecting = true;
                block.Buffer.MoveTo(layout.LineAt(input.Y).PositionAt(input.X), input.Shift);
                block.Column = null;
                return;
            }
        }

        Finish();
        _block = new Block
        {
            Raster = new LiveRaster(context.Document, "Text"), Secondary = input.Secondary,
            X = Math.Round(input.X), Y = Math.Round(input.Y),
        };
        // Now, so that the first letter does not wait for it.
        _block.Raster.Prepare();
        context.SettingsChanged += Redraw;
        context.ColorsChanged += Redraw;
        Redraw();
    }

    public void PointerMove(ToolInput input)
    {
        if (_block is not { Layout: { } layout } block) return;
        if (_moving is { } move)
        {
            double x = move.FromX + Math.Round(input.X - move.X), y = move.FromY + Math.Round(input.Y - move.Y);
            if (x == block.X && y == block.Y) return;
            (block.X, block.Y) = (x, y);
            Redraw();
        }
        else if (_selecting)
            block.Buffer.MoveTo(layout.LineAt(input.Y).PositionAt(input.X), extend: true);
    }

    public void PointerUp(ToolInput input)
    {
        PointerMove(input);
        _moving = null;
        _selecting = false;
    }

    public bool Nudge(int dx, int dy)
    {
        if (_block is not { } block) return false;
        (block.X, block.Y) = (block.X + dx, block.Y + dy);
        Redraw();
        return true;
    }

    public void TypeText(string text)
    {
        if (_block is not { } block || text.Length == 0) return;
        block.Buffer.Insert(text);
        block.Column = null;
        Redraw();
    }

    public bool KeyPress(TextKey key, bool ctrl, bool shift)
    {
        if (_block is not { Layout: { } layout } block) return false;
        var buffer = block.Buffer;
        var before = (buffer.Text, buffer.Caret, buffer.Anchor);
        // Without Shift, Left and Right first collapse a selection to that side.
        bool collapse = !shift && !ctrl && buffer.Caret != buffer.Anchor;
        float? column = null;

        switch (key)
        {
            case TextKey.Left:
                buffer.MoveTo(collapse ? buffer.SelectionStart
                    : ctrl ? buffer.PreviousWord(buffer.Caret) : buffer.Previous(buffer.Caret), shift);
                break;
            case TextKey.Right:
                buffer.MoveTo(collapse ? buffer.SelectionEnd
                    : ctrl ? buffer.NextWord(buffer.Caret) : buffer.Next(buffer.Caret), shift);
                break;
            case TextKey.Up or TextKey.Down:
                var line = layout.LineOf(buffer.Caret);
                int to = layout.Lines.IndexOf(line) + (key == TextKey.Up ? -1 : 1);
                if (to < 0 || to >= layout.Lines.Count) break;
                column = block.Column ?? line.XOf(buffer.Caret);
                buffer.MoveTo(layout.Lines[to].PositionAt(column.Value), shift);
                break;
            case TextKey.Home:
                buffer.MoveTo(ctrl ? 0 : buffer.LineStart(buffer.Caret), shift);
                break;
            case TextKey.End:
                buffer.MoveTo(ctrl ? buffer.Text.Length : buffer.LineEnd(buffer.Caret), shift);
                break;
            case TextKey.Backspace:
                buffer.Delete(forward: false, word: ctrl);
                break;
            case TextKey.Delete:
                buffer.Delete(forward: true, word: ctrl);
                break;
            case TextKey.Enter:
                buffer.Insert("\n");
                break;
            case TextKey.SelectAll:
                buffer.SelectAll();
                break;
        }

        block.Column = column;
        if (buffer.Text != before.Text) Redraw();
        return before != (buffer.Text, buffer.Caret, buffer.Anchor);
    }

    public void Finish()
    {
        _block?.Raster.Commit();
        End();
    }

    public void Cancel() => End();

    private void End()
    {
        _moving = null;
        _selecting = false;
        if (_block is null) return;
        context.SettingsChanged -= Redraw;
        context.ColorsChanged -= Redraw;
        _block.Raster.Dispose();
        _block.Layout?.Dispose();
        _block = null;
    }

    private static bool Inside(TextLayout layout, ToolInput input, double slack)
    {
        double left = layout.Lines.Min(l => l.Left), right = layout.Lines.Max(l => l.Left + l.Width);
        double top = layout.Lines[0].Top, bottom = top + layout.Lines.Count * layout.LineHeight;
        return input.X >= left - slack && input.X <= right + slack && input.Y >= top && input.Y <= bottom;
    }

    /// <summary>Below the end of the text, where it covers no characters.</summary>
    private (double X, double Y) Handle(TextLayout layout)
    {
        double offset = HandleOffset * context.ImagePixelsPerScreenPixel;
        var last = layout.Lines[^1];
        return (layout.Lines.Max(l => l.Left + l.Width) + offset, last.Top + layout.LineHeight + offset);
    }

    private void Redraw()
    {
        if (_block is not { } block) return;
        block.Layout?.Dispose();
        var layout = block.Layout = new TextLayout(context, _fonts, block.Buffer.Text, block.X, block.Y);

        if (block.Buffer.Text.Length == 0 && !block.Raster.IsDrawing) return;

        // Generous around the lines: italics and accents reach past their advance widths.
        float spill = layout.LineHeight;
        var bounds = new SKRect(
            layout.Lines.Min(l => l.Left) - spill, layout.Lines[0].Top - spill,
            layout.Lines.Max(l => l.Left + l.Width) + spill,
            layout.Lines[^1].Top + layout.LineHeight + spill);
        using var pen = Pens.Fill(context);
        float thickness = Math.Max(1, layout.Font.Size / 16);
        bool underline = context.Underline, strikeout = context.Strikeout;

        block.Raster.Draw(new RasterLayer(
            bounds,
            canvas =>
            {
                foreach (var line in layout.Lines)
                {
                    float baseline = MathF.Round(line.Top + layout.Ascent);
                    foreach (var c in line.Clusters)
                    {
                        canvas.DrawText(c.Text, c.X, baseline, c.Font, pen);
                        foreach (var mark in c.Marks)
                            canvas.DrawText(mark.Text, c.X + mark.X, baseline + mark.Y, c.Font, pen);
                    }
                    if (line.Width == 0) continue;
                    if (underline)
                        canvas.DrawRect(line.Left, baseline + thickness, line.Width, thickness, pen);
                    if (strikeout)
                        canvas.DrawRect(line.Left, baseline - layout.Ascent * 0.3f, line.Width, thickness, pen);
                }
            },
            ColorPaint.For(context, block.Secondary),
            ColorPaint.Solid(context, block.Secondary)));
    }
}
