namespace Palitra.Core;

public sealed partial class Document
{
    /// <summary>Raised when the selection changes, including by undo and redo.</summary>
    public event Action? SelectionChanged;

    /// <summary>
    /// Combines a shape with the selection. Inside an unfinished edit, the change becomes
    /// part of that edit's history entry.
    /// </summary>
    public void Select(SelectionMask mask, CombineMode mode)
    {
        if (mask.Width != Width || mask.Height != Height)
            throw new ArgumentException("The mask must be the size of the document.", nameof(mask));
        var old = Selection.Mask;
        bool hadNone = Selection.IsEmpty;

        byte Combined(int x, int y)
        {
            byte shape = mask[x, y];
            // With nothing selected, the old shape counts as blank when combining.
            byte current = hadNone ? (byte)0 : old.Coverage(x, y);
            return mode switch
            {
                CombineMode.Add => Math.Max(current, shape),
                CombineMode.Subtract => (byte)Math.Min(current, 255 - shape),
                CombineMode.Intersect => Math.Min(current, shape),
                CombineMode.Xor => (byte)Math.Abs(current - shape),
                _ => shape,
            };
        }

        ChangeSelection("Select", SelectionData.Create(Width, Height, Combined));
    }

    public void SelectAll() =>
        ChangeSelection("Select all", SelectionData.Create(Width, Height, (_, _) => 255));

    public void Deselect() => ChangeSelection("Deselect", SelectionData.None);

    public void InvertSelection()
    {
        if (Selection.IsEmpty) return;
        var old = Selection.Mask;
        ChangeSelection("Invert selection",
            SelectionData.Create(Width, Height, (x, y) => (byte)(255 - old.Coverage(x, y))));
    }

    private void ChangeSelection(string name, SelectionData mask)
    {
        var old = Selection.Mask;
        if (mask.SameAs(old)) return;
        SetMask(mask);
        if (_pending is null) History.Push(new SelectionEntry(name, old, mask));
    }

    internal void SetMask(SelectionData mask)
    {
        if (ReferenceEquals(mask, Selection.Mask)) return;
        Selection.Mask = mask;
        SelectionChanged?.Invoke();
    }
}

internal sealed class SelectionEntry(string name, SelectionData before, SelectionData after) : IHistoryEntry
{
    public string Name => name;
    public void Undo(Document document) => document.SetMask(before);
    public void Redo(Document document) => document.SetMask(after);
}
