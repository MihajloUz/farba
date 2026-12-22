using Palitra.Core;
using Palitra.Tools.Drawing;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>
/// Draws a line, then lets it be bent by four nubs, moved and turned until
/// <see cref="Finish"/>.
/// </summary>
public sealed class LineTool(ToolContext context) : ITool
{
    // Screen pixels.
    private const double Reach = 8;
    private const double MoveOffset = 16;
    private const double Margin = 24;

    private sealed class Line
    {
        public required Document Document;
        public required bool Secondary;
        public (double X, double Y)[] Points = new (double, double)[4];
        public double Angle;
        public LiveRaster? Raster;
    }

    private enum Gesture { Draw, Nub, Move, Rotate }

    private sealed record Drag(
        Gesture Gesture, double X, double Y, (double X, double Y)[] From, double FromAngle,
        bool Secondary, int Nub = 0);

    private Line? _line;
    private Drag? _drag;

    public string Id => "line";
    public bool HasLiveEdit => _line?.Raster is not null;
    public double? Angle => _line is { Raster: not null } l ? l.Angle * 180 / Math.PI : null;

    public ToolOverlay? Overlay
    {
        get
        {
            if (_line is not { Raster: not null } line) return null;
            var handles = line.Points.Select(p => new ToolHandle(p.X, p.Y, HandleKind.Point)).ToList();
            var move = MoveHandle(line);
            handles.Add(new ToolHandle(move.X, move.Y, HandleKind.Move));
            return new ToolOverlay([], handles);
        }
    }

    public void PointerDown(ToolInput input)
    {
        if (_drag is not null) return;
        if (_line is { } line && Take(line, input) is { } drag)
        {
            _drag = drag;
            return;
        }

        Finish();
        _line = new Line { Document = context.Document, Secondary = input.Secondary };
        _drag = new Drag(Gesture.Draw, input.X, input.Y, [], 0, input.Secondary);
    }

    public void PointerMove(ToolInput input)
    {
        if (_drag is not { } drag || _line is not { } line) return;
        double dx = input.X - drag.X, dy = input.Y - drag.Y;
        switch (drag.Gesture)
        {
            case Gesture.Draw:
                Stretch(line, drag, input);
                break;
            case Gesture.Nub:
                var points = drag.From.ToArray();
                points[drag.Nub] = (points[drag.Nub].X + dx, points[drag.Nub].Y + dy);
                Change(line, points);
                break;
            case Gesture.Move:
                Change(line, [.. drag.From.Select(p => (p.X + dx, p.Y + dy))]);
                break;
            case Gesture.Rotate:
                var middle = Middle(drag.From);
                double turn = Math.Atan2(input.Y - middle.Y, input.X - middle.X)
                    - Math.Atan2(drag.Y - middle.Y, drag.X - middle.X);
                double angle = drag.FromAngle + turn;
                if (input.Shift) angle = Math.Round(angle / (Math.PI / 12)) * (Math.PI / 12);
                Rotate(line, drag.From, angle - drag.FromAngle, drag.FromAngle);
                break;
        }
    }

    public void PointerUp(ToolInput input)
    {
        if (_drag is null) return;
        PointerMove(input);
        _drag = null;
        if (_line is { Raster: null }) _line = null; // a click, not a line
    }

    public bool Nudge(int dx, int dy)
    {
        if (_line is not { Raster: not null } line) return false;
        // With the right button held, the arrows turn the line by whole degrees.
        if (_drag is { Secondary: true })
            Rotate(line, line.Points, (dx + dy) * Math.PI / 180, line.Angle);
        else
            Change(line, [.. line.Points.Select(p => (p.X + dx, p.Y + dy))]);
        return true;
    }

    public void Finish()
    {
        _line?.Raster?.Commit();
        End();
    }

    public void Cancel() => End();

    private void End()
    {
        if (_line?.Raster is { } raster)
        {
            context.SettingsChanged -= Redraw;
            context.ColorsChanged -= Redraw;
            raster.Dispose();
        }
        _line = null;
        _drag = null;
    }

    /// <summary>The drag a press on the live line starts, or null when it misses.</summary>
    private Drag? Take(Line line, ToolInput input)
    {
        double screen = context.ImagePixelsPerScreenPixel;
        bool Near((double X, double Y) p) =>
            Math.Abs(p.X - input.X) <= Reach * screen && Math.Abs(p.Y - input.Y) <= Reach * screen;
        Drag Start(Gesture gesture, int nub = 0) =>
            new(gesture, input.X, input.Y, [.. line.Points], line.Angle, input.Secondary, nub);

        if (!input.Secondary)
        {
            // The nearest nub in reach. On a short line several are, so the ends come first
            // and win ties.
            int[] order = [3, 0, 2, 1];
            var reached = order.Where(i => Near(line.Points[i])).ToList();
            if (reached.Count > 0)
                return Start(Gesture.Nub, reached.MinBy(i => Squared(line.Points[i], input.X, input.Y)));
            return Near(MoveHandle(line)) ? Start(Gesture.Move) : null;
        }

        double margin = Margin * screen;
        bool close = input.X >= line.Points.Min(p => p.X) - margin && input.X <= line.Points.Max(p => p.X) + margin
            && input.Y >= line.Points.Min(p => p.Y) - margin && input.Y <= line.Points.Max(p => p.Y) + margin;
        return close ? Start(Gesture.Rotate) : null;
    }

    private static double Squared((double X, double Y) p, double x, double y) =>
        (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);

    /// <summary>
    /// Past the end of the line, in the direction it is heading, and further out if a bent
    /// line still has a nub there.
    /// </summary>
    private (double X, double Y) MoveHandle(Line line)
    {
        var end = line.Points[3];
        double dx = 1, dy = 1;
        for (int i = 2; i >= 0; i--)
        {
            (dx, dy) = (end.X - line.Points[i].X, end.Y - line.Points[i].Y);
            if (dx != 0 || dy != 0) break;
        }
        double length = Math.Sqrt(dx * dx + dy * dy);
        (dx, dy) = length == 0 ? (1, 0) : (dx / length, dy / length);

        double screen = context.ImagePixelsPerScreenPixel;
        for (double distance = MoveOffset * 1.5 * screen; ; distance += Reach * screen)
        {
            var at = (X: end.X + dx * distance, Y: end.Y + dy * distance);
            bool clear = line.Points.All(p =>
                Math.Max(Math.Abs(p.X - at.X), Math.Abs(p.Y - at.Y)) > 2 * Reach * screen);
            if (clear) return at;
        }
    }

    private static (double X, double Y) Middle((double X, double Y)[] points) =>
        ((points.Min(p => p.X) + points.Max(p => p.X)) / 2, (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2);

    private void Rotate(Line line, (double X, double Y)[] from, double turn, double fromAngle)
    {
        var (cx, cy) = Middle(from);
        double cos = Math.Cos(turn), sin = Math.Sin(turn);
        line.Angle = Math.IEEERemainder(fromAngle + turn, 2 * Math.PI);
        Change(line, [.. from.Select(p =>
            (cx + (p.X - cx) * cos - (p.Y - cy) * sin, cy + (p.X - cx) * sin + (p.Y - cy) * cos))]);
    }

    /// <summary>Lays out the new line from the press to the pointer.</summary>
    private void Stretch(Line line, Drag drag, ToolInput input)
    {
        double dx = input.X - drag.X, dy = input.Y - drag.Y;
        if (input.Shift)
        {
            double step = Math.PI / 12, angle = Math.Round(Math.Atan2(dy, dx) / step) * step;
            double length = Math.Sqrt(dx * dx + dy * dy);
            (dx, dy) = (length * Math.Cos(angle), length * Math.Sin(angle));
        }
        if (line.Raster is null && dx * dx + dy * dy < 1) return;

        // With Alt the press is the middle of the line.
        double fromX = input.Alt ? drag.X - dx : drag.X, fromY = input.Alt ? drag.Y - dy : drag.Y;
        double toX = drag.X + dx, toY = drag.Y + dy;
        var points = Enumerable.Range(0, 4)
            .Select(i => (fromX + (toX - fromX) * i / 3, fromY + (toY - fromY) * i / 3))
            .ToArray();
        if (line.Raster is null)
        {
            line.Points = points;
            line.Raster = new LiveRaster(line.Document, "Line");
            context.SettingsChanged += Redraw;
            context.ColorsChanged += Redraw;
            Redraw();
        }
        else Change(line, points);
    }

    private void Change(Line line, (double X, double Y)[] points)
    {
        if (points.SequenceEqual(line.Points)) return;
        line.Points = points;
        Redraw();
    }

    private void Redraw()
    {
        if (_line is not { Raster: { } raster } line) return;
        using var curve = CurvePath(line.Points, context.CurveType);
        using var stroke = Pens.Stroke(context);
        using var ends = LineEnds.For(context, curve);
        var path = ends.Line;
        var heads = ends.Heads;

        var bounds = path.Bounds;
        foreach (var head in heads) bounds.Union(head.Path.Bounds);
        float reach = stroke.StrokeWidth * stroke.StrokeMiter;
        bounds.Inflate(reach, reach);

        raster.Draw(new RasterLayer(
            bounds,
            canvas =>
            {
                canvas.DrawPath(path, stroke);
                foreach (var head in heads) canvas.DrawPath(head.Path, head.Pen);
            },
            ColorPaint.For(context, line.Secondary),
            ColorPaint.Solid(context, line.Secondary)));
    }

    /// <summary>
    /// A spline runs through all four points; a Bézier curve runs from the first to the last
    /// and is only pulled toward the two between.
    /// </summary>
    private static SKPath CurvePath((double X, double Y)[] points, CurveType type)
    {
        var p = points.Select(q => new SKPoint((float)q.X, (float)q.Y)).ToArray();
        var path = new SKPath();
        path.MoveTo(p[0]);
        if (type == CurveType.Bezier)
        {
            path.CubicTo(p[1], p[2], p[3]);
            return path;
        }
        for (int i = 0; i < 3; i++)
        {
            // Catmull-Rom: the direction at a point follows its two neighbors.
            SKPoint before = p[Math.Max(i - 1, 0)], from = p[i], to = p[i + 1], after = p[Math.Min(i + 2, 3)];
            path.CubicTo(
                new SKPoint(from.X + (to.X - before.X) / 6, from.Y + (to.Y - before.Y) / 6),
                new SKPoint(to.X - (after.X - from.X) / 6, to.Y - (after.Y - from.Y) / 6),
                to);
        }
        return path;
    }
}
