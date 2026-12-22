namespace Palitra.Core;

public sealed class History
{
    private readonly Document _document;
    private readonly List<IHistoryEntry> _entries = [];
    private IHistoryEntry? _saved;

    internal History(Document document) => _document = document;

    /// <summary>All entries, oldest first. Those from <see cref="Position"/> on are undone.</summary>
    public IReadOnlyList<IHistoryEntry> Entries => _entries;

    /// <summary>Number of entries currently applied.</summary>
    public int Position { get; private set; }

    public bool CanUndo => Position > 0;
    public bool CanRedo => Position < _entries.Count;

    /// <summary>Raised after an entry is added, undone or redone.</summary>
    public event Action? Changed;

    private IHistoryEntry? Current => Position == 0 ? null : _entries[Position - 1];

    internal bool IsDirty => !ReferenceEquals(Current, _saved);

    internal void MarkSaved() => _saved = Current;

    internal void Push(IHistoryEntry entry)
    {
        _entries.RemoveRange(Position, _entries.Count - Position);
        _entries.Add(entry);
        Position++;
        Changed?.Invoke();
    }

    /// <summary>While an edit is unfinished, this only cancels that edit.</summary>
    public void Undo()
    {
        if (_document.CancelPendingEdit() || !CanUndo) return;
        _entries[--Position].Undo(_document);
        Changed?.Invoke();
    }

    public void Redo()
    {
        _document.CancelPendingEdit();
        if (!CanRedo) return;
        _entries[Position++].Redo(_document);
        Changed?.Invoke();
    }
}
