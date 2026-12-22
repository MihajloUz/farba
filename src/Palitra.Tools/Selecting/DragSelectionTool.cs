using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Press, drag, release: shows the shape while dragging, then selects it once.</summary>
public abstract class DragSelectionTool : ITool
{
    private Document? _document;
    private CombineMode _mode;

    private protected DragSelectionTool(ToolContext context) => Context = context;

    public abstract string Id { get; }
    private protected ToolContext Context { get; }

    public ToolOverlay? Overlay => _document is null ? null : new ToolOverlay(Outline(), []);

    private protected abstract void Start(ToolInput input);
    private protected abstract void Extend(ToolInput input);
    private protected abstract IReadOnlyList<(double X, double Y)> Outline();

    public void PointerDown(ToolInput input)
    {
        if (_document is not null) return;
        _document = Context.Document;
        _mode = ModeFor(input);
        Start(input);
    }

    public void PointerMove(ToolInput input)
    {
        if (_document is not null) Extend(input);
    }

    public void PointerUp(ToolInput input)
    {
        if (_document is null) return;
        Extend(input);
        Finish();
    }

    public void Finish()
    {
        if (_document is not { } document) return;
        _document = null;
        var (mask, empty) = PolygonMask.Create(
            document.Width, document.Height, Outline(), Context.SelectionAntialias);
        if (!empty) document.Select(mask, _mode);
        // A click without a shape: clears the selection, but only where that is what the mode means.
        else if (_mode is CombineMode.Replace or CombineMode.Intersect && !document.Selection.IsEmpty)
            document.Deselect();
    }

    public void Cancel() => _document = null;

    private CombineMode ModeFor(ToolInput input) =>
        input.Ctrl ? (input.Secondary ? CombineMode.Xor : CombineMode.Add)
        : input.Alt ? (input.Secondary ? CombineMode.Intersect : CombineMode.Subtract)
        : Context.CombineMode;
}
