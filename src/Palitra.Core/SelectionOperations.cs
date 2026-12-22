namespace Palitra.Core;

public sealed partial class Document
{
    /// <summary>Raised when the selection changes, including by undo and redo.</summary>
    public event Action? SelectionChanged;

    /// <summary>
    /// Combines a shape with the selection. <paramref name="coverage"/> is only asked about
    /// pixels inside <paramref name="area"/>. Inside an unfinished edit, the change becomes
    /// part of that edit's history entry.
    /// </summary>
    public void Select(string name, RectI area, Func<int, int, byte> coverage, SelectionMode mode)
    {
        area = area.Intersect(CanvasBounds);
        var old = Selection.Mask;
        bool hadNone = Selection.IsEmpty;

        byte Combined(int x, int y)
        {
            bool inside = x >= area.X && y >= area.Y && x < area.X + area.Width && y < area.Y + area.Height;
            byte shape = inside ? coverage(x, y) : (byte)0;
            // With nothing selected, the old shape counts as blank when combining.
            byte current = hadNone ? (byte)0 : old.Coverage(x, y);
            return mode switch
            {
                SelectionMode.Add => Math.Max(current, shape),
                SelectionMode.Subtract => (byte)Math.Min(current, 255 - shape),
                SelectionMode.Intersect => Math.Min(current, shape),
                SelectionMode.Invert => (byte)Math.Abs(current - shape),
                _ => shape,
            };
        }

        ChangeSelection(name, SelectionMask.Create(Width, Height, Combined));
    }

    public void SelectAll() =>
        ChangeSelection("Select all", SelectionMask.Create(Width, Height, (_, _) => 255));

    public void Deselect() => ChangeSelection("Deselect", SelectionMask.None);

    public void InvertSelection()
    {
        if (Selection.IsEmpty) return;
        var old = Selection.Mask;
        ChangeSelection("Invert selection",
            SelectionMask.Create(Width, Height, (x, y) => (byte)(255 - old.Coverage(x, y))));
    }

    private void ChangeSelection(string name, SelectionMask mask)
    {
        var old = Selection.Mask;
        if (mask.SameAs(old)) return;
        SetMask(mask);
        if (_pending is null) History.Push(new SelectionEntry(name, old, mask));
    }

    internal void SetMask(SelectionMask mask)
    {
        if (ReferenceEquals(mask, Selection.Mask)) return;
        Selection.Mask = mask;
        SelectionChanged?.Invoke();
    }
}

internal sealed class SelectionEntry(string name, SelectionMask before, SelectionMask after) : IHistoryEntry
{
    public string Name => name;
    public void Undo(Document document) => document.SetMask(before);
    public void Redo(Document document) => document.SetMask(after);
}
