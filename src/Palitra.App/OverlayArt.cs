using Avalonia;
using Avalonia.Media;
using Palitra.Core;

namespace Palitra.App;

/// <summary>One thing drawn above the canvas. Handles use only <see cref="Mark.From"/>.</summary>
public enum MarkKind { Outline, Highlight, Caret, Square, Dot, Pivot, Arrows, Target }

public readonly record struct Mark(MarkKind Kind, Point From, Point To);

/// <summary>
/// Turns a tool's overlay into marks in view coordinates. Positions follow the zoom; handle
/// sizes and line widths do not.
/// </summary>
public static class OverlayArt
{
    public static List<Mark> Of(ToolOverlay overlay, Viewport view)
    {
        Point At((double X, double Y) p) => view.ToView(new Point(p.X, p.Y));
        var marks = new List<Mark>();
        foreach (var r in overlay.Highlights)
            marks.Add(new Mark(MarkKind.Highlight, At((r.X, r.Y)), At((r.X + r.Width, r.Y + r.Height))));

        var outline = overlay.Outline;
        var lines = overlay.OpenOutline ? outline.Count - 1 : outline.Count;
        for (var i = 0; i < lines; i++)
            marks.Add(new Mark(MarkKind.Outline, At(outline[i]), At(outline[(i + 1) % outline.Count])));

        if (overlay.Caret is { } caret)
            marks.Add(new Mark(MarkKind.Caret, At(caret.Top), At(caret.Bottom)));

        foreach (var handle in overlay.Handles)
        {
            var at = At((handle.X, handle.Y));
            var kind = handle.Kind switch
            {
                HandleKind.Scale => MarkKind.Square,
                HandleKind.RotationCenter => MarkKind.Pivot,
                HandleKind.Move => MarkKind.Arrows,
                HandleKind.CloneSource => MarkKind.Target,
                _ => MarkKind.Dot,
            };
            marks.Add(new Mark(kind, at, at));
        }
        return marks;
    }

    /// <param name="under">A light pen drawn below the dark <paramref name="over"/>, to read on any picture.</param>
    public static void Draw(DrawingContext context, IEnumerable<Mark> marks, IBrush accent, IPen under, IPen over)
    {
        var edge = new Pen(accent, 1.5);
        var light = new Pen(Brushes.White, 3);
        var dark = new Pen(Brushes.Black, 1);
        var tint = accent is ISolidColorBrush solid
            ? new SolidColorBrush(solid.Color, 0.35)
            : new SolidColorBrush(Colors.DodgerBlue, 0.35);

        foreach (var (kind, from, to) in marks)
            switch (kind)
            {
                case MarkKind.Outline:
                    context.DrawLine(under, from, to);
                    context.DrawLine(over, from, to);
                    break;
                case MarkKind.Highlight:
                    context.FillRectangle(tint, new Rect(from, to));
                    break;
                case MarkKind.Caret:
                    context.DrawLine(light, from, to);
                    context.DrawLine(dark, from, to);
                    break;
                case MarkKind.Square:
                    context.DrawRectangle(Brushes.White, edge, new Rect(from.X - 4, from.Y - 4, 8, 8));
                    break;
                case MarkKind.Dot:
                    context.DrawEllipse(Brushes.White, edge, from, 5, 5);
                    break;
                case MarkKind.Pivot:
                    context.DrawEllipse(Brushes.White, edge, from, 5, 5);
                    context.DrawEllipse(accent, null, from, 1.5, 1.5);
                    break;
                case MarkKind.Arrows:
                    context.DrawEllipse(Brushes.White, edge, from, 8, 8);
                    DrawArrows(context, edge, from);
                    break;
                case MarkKind.Target:
                    foreach (var pen in new[] { light, dark })
                    {
                        context.DrawEllipse(null, pen, from, 6, 6);
                        context.DrawLine(pen, from - new Point(10, 0), from - new Point(3, 0));
                        context.DrawLine(pen, from + new Point(3, 0), from + new Point(10, 0));
                        context.DrawLine(pen, from - new Point(0, 10), from - new Point(0, 3));
                        context.DrawLine(pen, from + new Point(0, 3), from + new Point(0, 10));
                    }
                    break;
            }
    }

    /// <summary>A cross with a head on each arm: the handle that moves the whole thing.</summary>
    private static void DrawArrows(DrawingContext context, IPen pen, Point center)
    {
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var tip = center + new Point(dx * 5.5, dy * 5.5);
            context.DrawLine(pen, center, tip);
            context.DrawLine(pen, tip, tip + new Point(-dx * 2 - dy * 2, -dy * 2 - dx * 2));
            context.DrawLine(pen, tip, tip + new Point(-dx * 2 + dy * 2, -dy * 2 + dx * 2));
        }
    }
}
