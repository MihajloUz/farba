using Palitra.Core;

namespace Palitra.Tools.Moving;

/// <summary>Moves, scales and rotates the selection outline. Pixels stay where they are.</summary>
public sealed class MoveSelectionTool(ToolContext context) : MoveTool(context)
{
    private SelectionSnapshot? _original;

    public override string Id => "move-selection";

    private protected override object Settings => Context.SelectionAntialias;

    private protected override string EntryName => "Move selection";

    private protected override RectI? BoxOf(Document document) =>
        document.Selection.IsEmpty ? null : document.Selection.Bounds;

    private protected override void Capture(Session session) =>
        _original = new SelectionSnapshot(session.Document.Selection, session.Box);

    // Rebuilding the mask is too slow for every pointer event, so only the overlay follows a drag.
    private protected override void Settle(Session session) => _original!.Apply(
        session.Document, session.Transform,
        Context.SelectionAntialias ? Resampling.Bilinear : Resampling.Nearest);
}
