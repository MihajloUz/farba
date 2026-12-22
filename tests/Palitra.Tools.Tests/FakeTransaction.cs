using Palitra.Core;

namespace Palitra.Tools.Tests;

/// <summary>
/// In-memory stand-in for a document edit. Dispose restores only touched areas,
/// so a write without a Touch shows up as a test failure.
/// </summary>
internal sealed class FakeTransaction(Surface target) : IEditTransaction
{
    private readonly Surface _before = target.Clone();
    private readonly List<RectI> _touched = [];

    public Surface Target => target;
    public bool Committed { get; private set; }
    public bool Disposed { get; private set; }

    public void Touch(RectI area) => _touched.Add(area.Intersect(new RectI(0, 0, target.Width, target.Height)));

    public void Commit() => Committed = true;

    public void Dispose()
    {
        Disposed = true;
        if (Committed) return;
        foreach (var r in _touched)
            for (int y = r.Y; y < r.Y + r.Height; y++)
                _before.Row(y).Slice(r.X, r.Width).CopyTo(target.Row(y)[r.X..]);
    }
}
