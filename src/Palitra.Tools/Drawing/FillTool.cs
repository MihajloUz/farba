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
        public Surface? Image;
        public int X, Y;
        public bool Secondary, Flip;
        public RectI Painted;
        public (int, FloodMode, SampleSource, ToleranceAlpha, bool) Settings;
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
            X = x, Y = y, Secondary = input.Secondary, Flip = input.Shift,
        };
        context.ColorsChanged += Refresh;
        context.SettingsChanged += OnSettingsChanged;
        Refresh();
    }

    public void PointerMove(ToolInput input) { }
    public void PointerUp(ToolInput input) { }

    private (int, FloodMode, SampleSource, ToleranceAlpha, bool) FillSettings =>
        (context.Tolerance, context.FloodMode, context.SampleSource, context.ToleranceAlpha, context.Overwrite);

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

        var old = live.Painted;
        if (!old.IsEmpty)
        {
            live.Edit.Touch(old);
            for (int y = old.Y; y < old.Y + old.Height; y++)
                live.Original.Row(y).Slice(old.X, old.Width).CopyTo(target.Row(y)[old.X..]);
        }

        var source = live.Original;
        if (context.SampleSource == SampleSource.Image)
            source = live.Image ??= Composite.Area(live.Document, new RectI(0, 0, target.Width, target.Height));

        var mode = context.FloodMode;
        if (live.Flip) mode = mode == FloodMode.Global ? FloodMode.Contiguous : FloodMode.Global;
        Func<int, int, byte> coverage = live.Document.Selection.Coverage;
        var (mask, bounds) = FloodFill.Find(source, coverage, live.X, live.Y, context.Tolerance, mode);
        live.Painted = bounds;
        if (bounds.IsEmpty) return;

        live.Edit.Touch(bounds);
        var paint = ColorPaint.For(context, live.Secondary);
        for (int y = bounds.Y; y < bounds.Y + bounds.Height; y++)
        {
            var row = target.Row(y);
            var before = live.Original.Row(y);
            for (int x = bounds.X; x < bounds.X + bounds.Width; x++)
                if (mask[y * target.Width + x])
                    row[x] = paint(before[x], coverage(x, y) / 255f);
        }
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
        if (_live is { Painted.IsEmpty: false } live) live.Edit.Commit();
        Cancel();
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
