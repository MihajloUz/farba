using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>A point of a stroke, in image pixels, with pen pressure from 0 to 1.</summary>
internal readonly record struct StrokePoint(double X, double Y, float Pressure)
{
    public StrokePoint Toward(StrokePoint other, double t) => new(
        X + (other.X - X) * t, Y + (other.Y - Y) * t, (float)(Pressure + (other.Pressure - Pressure) * t));
}

/// <summary>Press, drag, release: one history entry per stroke.</summary>
public abstract class StrokeTool : ITool
{
    private IEditTransaction? _edit;
    private StrokeBuffer? _buffer;
    private StrokePoint _last, _drawnTo;

    private protected StrokeTool(ToolContext context) => Context = context;

    public abstract string Id { get; }
    private protected ToolContext Context { get; }
    private protected abstract string EntryName { get; }
    /// <summary>True during the first segment of a stroke.</summary>
    private protected bool IsStart { get; private set; }

    /// <summary>Returns how the stroke starting here changes a pixel at a strength from 0 to 1.</summary>
    private protected abstract PixelPaint Paint(ToolInput press, StrokeBuffer buffer);

    /// <summary>Called when a stroke is committed or cancelled.</summary>
    private protected virtual void Ended() { }

    /// <summary>False when this press is not the start of a stroke.</summary>
    private protected virtual bool Starts(ToolInput press) => true;

    /// <summary>Whether the path smoothing setting applies to this tool.</summary>
    private protected virtual bool CanSmooth => false;

    private protected abstract void Segment(
        IEditTransaction edit, StrokeBuffer buffer, StrokePoint from, StrokePoint to);

    public void PointerDown(ToolInput input)
    {
        if (_edit is not null || !Starts(input)) return;
        var document = Context.Document;
        _edit = document.BeginEdit(EntryName);
        _buffer = new StrokeBuffer(_edit.Target, document.Selection.Coverage);
        _buffer.Paint = Paint(input, _buffer);
        _last = _drawnTo = PointOf(input);
        IsStart = true;
        Segment(_edit, _buffer, _last, _last);
        IsStart = false;
    }

    public void PointerMove(ToolInput input)
    {
        if (_edit is null) return;
        var next = PointOf(input);
        if (CanSmooth && Context.SmoothPath)
        {
            // Curve to the midpoint of the newest segment, bending toward the previous point.
            var middle = _last.Toward(next, 0.5);
            Curve(_drawnTo, _last, middle);
            _drawnTo = middle;
        }
        else
        {
            Segment(_edit, _buffer!, _drawnTo, next);
            _drawnTo = next;
        }
        _last = next;
    }

    public void PointerUp(ToolInput input)
    {
        if (_edit is null) return;
        PointerMove(input);
        Finish();
    }

    private static StrokePoint PointOf(ToolInput input) => new(input.X, input.Y, input.Pressure);

    /// <summary>A quadratic curve, drawn as short straight segments.</summary>
    private void Curve(StrokePoint from, StrokePoint bend, StrokePoint to)
    {
        double length = Math.Sqrt(Math.Pow(bend.X - from.X, 2) + Math.Pow(bend.Y - from.Y, 2))
            + Math.Sqrt(Math.Pow(to.X - bend.X, 2) + Math.Pow(to.Y - bend.Y, 2));
        // Each piece repaints a tip-sized area, so large brushes get longer pieces.
        double piece = Math.Max(4, Context.BrushSize / 8);
        int steps = (int)Math.Clamp(Math.Ceiling(length / piece), 1, 64);
        var previous = from;
        for (int i = 1; i <= steps; i++)
        {
            double t = (double)i / steps;
            var point = from.Toward(bend, t).Toward(bend.Toward(to, t), t);
            Segment(_edit!, _buffer!, previous, point);
            previous = point;
        }
    }

    /// <summary>
    /// Commits the stroke drawn so far, also when the button is still down. A stroke that
    /// changed no pixel leaves no step, so it does not cost the steps that could be redone.
    /// </summary>
    public void Finish()
    {
        if (_edit is not null && _drawnTo != _last) Segment(_edit, _buffer!, _drawnTo, _last);
        if (_buffer?.Changed() == true) _edit!.Commit();
        End();
    }

    public void Cancel() => End();

    private void End()
    {
        _edit?.Dispose();
        _edit = null;
        _buffer = null;
        Ended();
    }
}
