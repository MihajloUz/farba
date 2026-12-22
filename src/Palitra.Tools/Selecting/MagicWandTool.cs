using Palitra.Core;
using Palitra.Tools.Drawing;

namespace Palitra.Tools.Selecting;

/// <summary>
/// Selects pixels that match the clicked one. The selection stays adjustable until
/// <see cref="Finish"/>: tolerance, flood mode and click point can still change.
/// </summary>
public sealed class MagicWandTool(ToolContext context) : ITool
{
    private const double HandleReach = 8; // screen pixels

    private sealed class Live
    {
        public required Document Document;
        public required IEditTransaction Edit;
        public required byte[] Mask;
        public int X, Y;
        public CombineMode Mode;
        public bool Flip;
        public (int, FloodMode, SampleSource, ToleranceAlpha) Settings;
    }

    private Live? _live;
    private bool _dragging;

    public string Id => "magic-wand";
    public bool HasLiveEdit => _live is not null;

    public ToolOverlay? Overlay => _live is { } live
        ? new ToolOverlay([], [new ToolHandle(live.X + 0.5, live.Y + 0.5, HandleKind.Move)])
        : null;

    public void PointerDown(ToolInput input)
    {
        int x = (int)Math.Floor(input.X), y = (int)Math.Floor(input.Y);
        if (OnHandle(input))
        {
            _dragging = true;
            return;
        }
        Finish();

        var document = context.Document;
        var mode = input.Ctrl ? (input.Secondary ? CombineMode.Xor : CombineMode.Add)
            : input.Alt ? (input.Secondary ? CombineMode.Intersect : CombineMode.Subtract)
            : context.CombineMode;
        if (x < 0 || y < 0 || x >= document.Width || y >= document.Height)
        {
            if (mode == CombineMode.Replace && !document.Selection.IsEmpty) document.Deselect();
            return;
        }
        _live = new Live
        {
            Document = document, Edit = document.BeginEdit("Magic wand"),
            Mask = new byte[document.Width * document.Height],
            X = x, Y = y, Mode = mode, Flip = input.Shift,
        };
        context.SettingsChanged += OnSettingsChanged;
        Apply();
    }

    public void PointerMove(ToolInput input)
    {
        if (_dragging) MoveTo((int)Math.Floor(input.X), (int)Math.Floor(input.Y));
    }

    public void PointerUp(ToolInput input)
    {
        PointerMove(input);
        _dragging = false;
    }

    public bool Nudge(int dx, int dy)
    {
        if (_live is not { } live) return false;
        MoveTo(live.X + dx, live.Y + dy);
        return true;
    }

    public void Finish()
    {
        _live?.Edit.Commit();
        Cancel();
    }

    public void Cancel()
    {
        _dragging = false;
        if (_live is null) return;
        context.SettingsChanged -= OnSettingsChanged;
        _live.Edit.Dispose();
        _live = null;
    }

    /// <summary>A plain left press near the click point drags it. Modifiers always start anew.</summary>
    private bool OnHandle(ToolInput input)
    {
        if (_live is not { } live || input.Secondary || input.Ctrl || input.Alt || input.Shift) return false;
        double reach = HandleReach * context.ImagePixelsPerScreenPixel;
        double dx = input.X - (live.X + 0.5), dy = input.Y - (live.Y + 0.5);
        return dx * dx + dy * dy <= reach * reach;
    }

    /// <summary>Keeps the click point on the canvas.</summary>
    private void MoveTo(int x, int y)
    {
        if (_live is not { } live) return;
        x = Math.Clamp(x, 0, live.Document.Width - 1);
        y = Math.Clamp(y, 0, live.Document.Height - 1);
        if (x == live.X && y == live.Y) return;
        (live.X, live.Y) = (x, y);
        Reapply();
    }

    private (int, FloodMode, SampleSource, ToleranceAlpha) Settings =>
        (context.Tolerance, context.FloodMode, context.SampleSource, context.ToleranceAlpha);

    private void OnSettingsChanged()
    {
        if (_live is { } live && live.Settings != Settings) Reapply();
    }

    private void Reapply()
    {
        var live = _live!;
        // Ending the edit restores the selection from before the click.
        live.Edit.Dispose();
        live.Edit = live.Document.BeginEdit("Magic wand");
        Apply();
    }

    private void Apply()
    {
        var live = _live!;
        var document = live.Document;
        live.Settings = Settings;

        var source = context.SampleSource == SampleSource.Image
            ? Composite.Area(document, new RectI(0, 0, document.Width, document.Height))
            : document.Layers[document.ActiveLayerIndex].Surface;
        var flood = context.FloodMode;
        if (live.Flip) flood = flood == FloodMode.Global ? FloodMode.Contiguous : FloodMode.Global;
        var (bounds, filled) = FloodFill.Find(
            source, null, live.X, live.Y, context.Tolerance, context.ToleranceAlpha, flood, live.Mask);

        var shape = new SelectionMask(document.Width, document.Height);
        Parallel.For(bounds.Y, bounds.Y + bounds.Height, y =>
        {
            var row = live.Mask.AsSpan(y * document.Width, document.Width);
            for (int x = bounds.X; x < bounds.X + bounds.Width; x++)
                if (row[x] == filled)
                    shape[x, y] = 255;
        });
        document.Select(shape, live.Mode);
    }
}
