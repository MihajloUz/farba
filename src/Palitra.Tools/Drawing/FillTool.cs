using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Fills matching pixels. The fill stays adjustable until <see cref="Finish"/>: color,
/// tolerance and click point can still change.
/// </summary>
public sealed class FillTool(ToolContext context) : ITool
{
    private sealed class Live
    {
        public required Document Document;
        public required IEditTransaction Edit;
        public required Surface Original;
        public required byte[] Mask;
        public Surface? Image;
        public int X, Y;
        public bool Secondary, Flip;
        public RectI Painted;
        public (int, FloodMode, SampleSource, ToleranceAlpha, bool, BlendMode) Settings;
    }

    private Live? _live;

    public string Id => "fill";
    public bool HasLiveEdit => _live is not null;

    public void PointerDown(ToolInput input)
    {
        Finish();
        var document = context.Document;
        var edit = document.BeginEdit("Fill");
        var target = edit.Target;
        int x = (int)Math.Floor(input.X), y = (int)Math.Floor(input.Y);
        if (x < 0 || y < 0 || x >= target.Width || y >= target.Height || document.Selection.Coverage(x, y) == 0)
        {
            edit.Dispose();
            return;
        }
        _live = new Live
        {
            Document = document, Edit = edit, Original = target.Clone(),
            Mask = new byte[target.Width * target.Height],
            X = x, Y = y, Secondary = input.Secondary, Flip = input.Shift,
        };
        context.ColorsChanged += Refresh;
        context.SettingsChanged += OnSettingsChanged;
        Refresh();
    }

    public void PointerMove(ToolInput input) { }
    public void PointerUp(ToolInput input) { }

    private (int, FloodMode, SampleSource, ToleranceAlpha, bool, BlendMode) FillSettings =>
        (context.Tolerance, context.FloodMode, context.SampleSource, context.ToleranceAlpha,
            context.Overwrite, context.BlendMode);

    private void OnSettingsChanged()
    {
        // Brush settings and the like would cost a full refill for nothing.
        if (_live is { } live && live.Settings != FillSettings) Refresh();
    }

    private void Refresh()
    {
        if (_live is not { } live) return;
        live.Settings = FillSettings;
        var target = live.Edit.Target;

        var source = live.Original;
        if (context.SampleSource == SampleSource.Image)
            source = live.Image ??= CompositeWithoutFill(live);

        var mode = context.FloodMode;
        if (live.Flip) mode = mode == FloodMode.Global ? FloodMode.Contiguous : FloodMode.Global;
        var selection = live.Document.Selection;
        var (bounds, filled) = FloodFill.Find(
            source, selection, live.X, live.Y, context.Tolerance, context.ToleranceAlpha, mode, live.Mask);

        var old = live.Painted;
        live.Painted = bounds;
        var changed = old.Union(bounds);
        if (changed.IsEmpty) return;
        live.Edit.Touch(changed);
        Repaint(live, selection, old, bounds, filled);
    }

    /// <summary>The visible image as it was before this fill.</summary>
    private static Surface CompositeWithoutFill(Live live)
    {
        var target = live.Edit.Target;
        var painted = live.Painted;
        if (!painted.IsEmpty)
        {
            live.Edit.Touch(painted);
            for (int y = painted.Y; y < painted.Y + painted.Height; y++)
                live.Original.Row(y).Slice(painted.X, painted.Width).CopyTo(target.Row(y)[painted.X..]);
        }
        return Composite.Area(live.Document, new RectI(0, 0, target.Width, target.Height));
    }

    /// <summary>Puts the old fill back and paints the new one, rows in parallel.</summary>
    private void Repaint(Live live, Selection selection, RectI old, RectI bounds, byte filled)
    {
        var target = live.Edit.Target;
        var color = live.Secondary ? context.Secondary : context.Primary;
        var paint = ColorPaint.For(context, live.Secondary);
        // At full strength these leave nothing of the old pixel, so a run is one block write.
        bool solid = selection.IsEmpty && ColorPaint.Solid(context, live.Secondary) is not null;
        var changed = old.Union(bounds);

        Parallel.For(changed.Y, changed.Y + changed.Height, y =>
        {
            var row = target.Row(y);
            var before = live.Original.Row(y);
            if (y >= old.Y && y < old.Y + old.Height)
                before.Slice(old.X, old.Width).CopyTo(row[old.X..]);
            if (y < bounds.Y || y >= bounds.Y + bounds.Height) return;

            var mask = live.Mask.AsSpan(y * target.Width, target.Width);
            int end = bounds.X + bounds.Width;
            for (int x = bounds.X; x < end;)
            {
                int start = mask[x..end].IndexOf(filled);
                if (start < 0) break;
                x += start;
                int length = mask[x..end].IndexOfAnyExcept(filled);
                if (length < 0) length = end - x;

                if (solid) row.Slice(x, length).Fill(color);
                else
                {
                    // Neighbors are often identical, so the last blend is reused.
                    Bgra under = default, result = default;
                    int lastCoverage = -1;
                    for (int i = x; i < x + length; i++)
                    {
                        int coverage = selection.Coverage(i, y);
                        if (coverage != lastCoverage || before[i] != under)
                        {
                            (under, lastCoverage) = (before[i], coverage);
                            result = paint(under, coverage / 255f);
                        }
                        row[i] = result;
                    }
                }
                x += length;
            }
        });
    }

    public bool Nudge(int dx, int dy)
    {
        if (_live is not { } live) return false;
        live.X += dx;
        live.Y += dy;
        Refresh();
        return true;
    }

    public void Finish()
    {
        if (_live is { } live && Differs(live)) live.Edit.Commit();
        Cancel();
    }

    /// <summary>A fill in the color already there leaves no step.</summary>
    private static bool Differs(Live live)
    {
        var area = live.Painted;
        for (int y = area.Y; y < area.Y + area.Height; y++)
            if (!live.Edit.Target.Row(y).Slice(area.X, area.Width)
                    .SequenceEqual(live.Original.Row(y).Slice(area.X, area.Width)))
                return true;
        return false;
    }

    public void Cancel()
    {
        if (_live is null) return;
        context.ColorsChanged -= Refresh;
        context.SettingsChanged -= OnSettingsChanged;
        _live.Edit.Dispose();
        _live = null;
    }
}
