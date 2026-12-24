using Palitra.Core;
using Palitra.Tools.Moving;

namespace Palitra.Tools.Adjustments;

/// <summary>
/// A live preview on the active layer. Every change of <see cref="Parameters"/> starts again
/// from the original pixels. If the document ends the edit, for example by undo, the session
/// becomes inactive and ignores further calls.
/// </summary>
public sealed class AdjustmentSession : IDisposable
{
    private readonly IAdjustment _adjustment;
    private readonly IEditTransaction _edit;
    private readonly SelectionSnapshot _selection;
    private readonly bool _solid;
    private readonly RectI _area;
    private readonly Surface _original;
    private AdjustmentParameters _parameters;
    private bool _closed;

    public AdjustmentSession(Document document, IAdjustment adjustment)
    {
        _adjustment = adjustment;
        _edit = document.BeginEdit(adjustment.Name);
        _area = document.Selection.IsEmpty
            ? new RectI(0, 0, document.Width, document.Height)
            : document.Selection.Bounds;
        _selection = new SelectionSnapshot(document.Selection, _area);
        _solid = _selection.IsSolid;

        var target = _edit.Target;
        _original = new Surface(_area.Width, _area.Height);
        for (int y = 0; y < _area.Height; y++)
        {
            target.Row(_area.Y + y).Slice(_area.X, _area.Width).CopyTo(_original.Row(y));
            var row = _original.Row(y);
            for (int x = 0; x < row.Length; x++)
                if (row[x].A > 0 && _selection[x, y] > 0)
                    Histogram.Add(row[x]);
        }

        _parameters = adjustment.Defaults;
        Apply();
    }

    /// <summary>The original pixels inside the selection, for the levels and curves editors.</summary>
    public Histogram Histogram { get; } = new();

    public AdjustmentParameters Parameters
    {
        get => _parameters;
        set
        {
            if (!IsActive) return;
            _parameters = value;
            Apply();
        }
    }

    public bool IsActive
    {
        get
        {
            if (_closed) return false;
            try
            {
                _ = _edit.Target;
                return true;
            }
            catch (InvalidOperationException)
            {
                // Ended from outside.
                _closed = true;
                return false;
            }
        }
    }

    /// <summary>Keeps the result as one undo step, or none if no pixel changed.</summary>
    public void Finish()
    {
        if (!IsActive) return;
        if (Changed()) _edit.Commit();
        else _edit.Dispose();
        _closed = true;
    }

    /// <summary>Restores the original pixels.</summary>
    public void Cancel()
    {
        _edit.Dispose();
        _closed = true;
    }

    public void Dispose() => Cancel();

    private void Apply()
    {
        var transform = _adjustment.Prepare(_parameters, Histogram);
        _edit.Touch(_area);
        var target = _edit.Target;

        Parallel.For(0, _area.Height, () => new Bgra[_area.Width], (y, _, adjusted) =>
        {
            var source = _original.Row(y);
            var row = target.Row(_area.Y + y).Slice(_area.X, _area.Width);
            transform(source, adjusted);

            if (_solid) adjusted.CopyTo(row);
            else
                for (int x = 0; x < row.Length; x++)
                    row[x] = Mix(source[x], adjusted[x], _selection[x, y]);
            return adjusted;
        }, _ => { });
    }

    private static Bgra Mix(Bgra from, Bgra to, int amount)
    {
        byte Channel(byte a, byte b) => (byte)((a * (255 - amount) + b * amount + 127) / 255);
        return new Bgra(Channel(from.B, to.B), Channel(from.G, to.G), Channel(from.R, to.R), Channel(from.A, to.A));
    }

    private bool Changed()
    {
        var target = _edit.Target;
        for (int y = 0; y < _area.Height; y++)
            if (!target.Row(_area.Y + y).Slice(_area.X, _area.Width).SequenceEqual(_original.Row(y)))
                return true;
        return false;
    }
}
