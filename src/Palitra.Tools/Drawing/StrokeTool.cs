using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>Press, drag, release: one history entry per stroke.</summary>
public abstract class StrokeTool : ITool
{
    private readonly Func<string, IEditTransaction> _begin;
    private readonly Func<int, int, byte> _coverage;
    private IEditTransaction? _edit;
    private StrokeBuffer? _buffer;
    private double _lastX, _lastY;

    private protected StrokeTool(
        ToolContext context,
        Func<string, IEditTransaction>? begin,
        Func<int, int, byte>? coverage)
    {
        Context = context;
        _begin = begin ?? (name => context.Document.BeginEdit(name));
        _coverage = coverage ?? ((x, y) => context.Document.Selection.Coverage(x, y));
    }

    public abstract string Id { get; }
    private protected ToolContext Context { get; }
    private protected abstract string EntryName { get; }
    /// <summary>True during the first segment of a stroke.</summary>
    private protected bool IsStart { get; private set; }

    /// <summary>Returns how this stroke changes a pixel at a strength from 0 to 1.</summary>
    private protected abstract Func<Bgra, float, Bgra> Paint(bool secondary);

    private protected abstract void Segment(
        IEditTransaction edit, StrokeBuffer buffer, double x0, double y0, double x1, double y1);

    public void PointerDown(ToolInput input)
    {
        if (_edit is not null) return;
        _edit = _begin(EntryName);
        _buffer = new StrokeBuffer(_edit.Target, _coverage, Paint(input.Secondary));
        (_lastX, _lastY) = (input.X, input.Y);
        IsStart = true;
        Segment(_edit, _buffer, _lastX, _lastY, _lastX, _lastY);
        IsStart = false;
    }

    public void PointerMove(ToolInput input)
    {
        if (_edit is null) return;
        Segment(_edit, _buffer!, _lastX, _lastY, input.X, input.Y);
        (_lastX, _lastY) = (input.X, input.Y);
    }

    public void PointerUp(ToolInput input)
    {
        if (_edit is null) return;
        PointerMove(input);
        _edit.Commit();
        End();
    }

    public void Cancel() => End();

    private void End()
    {
        _edit?.Dispose();
        _edit = null;
        _buffer = null;
    }
}
