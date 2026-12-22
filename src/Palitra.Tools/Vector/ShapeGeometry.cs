using Palitra.Core;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>
/// The outlines of the preset shapes, built to fill a box of the given size centered on the
/// origin.
/// </summary>
internal static class ShapeGeometry
{
    public static SKPath Build(ShapeKind kind, float width, float height, float cornerRadius)
    {
        var path = kind switch
        {
            ShapeKind.Rectangle => Box(path => path.AddRect(SKRect.Create(0, 0, width, height))),
            ShapeKind.RoundedRectangle => Box(path =>
            {
                float r = Math.Clamp(cornerRadius, 0, Math.Min(width, height) / 2);
                path.AddRoundRect(SKRect.Create(0, 0, width, height), r, r);
            }),
            ShapeKind.Ellipse => Box(path => path.AddOval(SKRect.Create(0, 0, width, height))),
            ShapeKind.Triangle => Polygon((0.5, 0), (1, 1), (0, 1)),
            ShapeKind.RightTriangle => Polygon((0, 0), (1, 1), (0, 1)),
            ShapeKind.Diamond => Polygon((0.5, 0), (1, 0.5), (0.5, 1), (0, 0.5)),
            ShapeKind.Parallelogram => Polygon((0.25, 0), (1, 0), (0.75, 1), (0, 1)),
            ShapeKind.Trapezoid => Polygon((0.2, 0), (0.8, 0), (1, 1), (0, 1)),
            ShapeKind.Pentagon => Regular(5, 1),
            ShapeKind.Hexagon => Regular(6, 1),
            ShapeKind.Octagon => Regular(8, 1, turn: Math.PI / 8),
            ShapeKind.FourPointStar => Regular(4, 0.38),
            ShapeKind.FivePointStar => Regular(5, 0.45),
            ShapeKind.SixPointStar => Regular(6, 0.55),
            ShapeKind.ArrowRight => Arrow(p => p),
            ShapeKind.ArrowLeft => Arrow(p => (1 - p.X, p.Y)),
            ShapeKind.ArrowDown => Arrow(p => (p.Y, p.X)),
            ShapeKind.ArrowUp => Arrow(p => (p.Y, 1 - p.X)),
            ShapeKind.DoubleArrow => Polygon(
                (0, 0.5), (0.3, 0), (0.3, 0.3), (0.7, 0.3), (0.7, 0),
                (1, 0.5), (0.7, 1), (0.7, 0.7), (0.3, 0.7), (0.3, 1)),
            ShapeKind.BoxBubble => Unit(path =>
            {
                path.MoveTo(0, 0);
                path.LineTo(1, 0);
                path.LineTo(1, 0.75f);
                path.LineTo(0.45f, 0.75f);
                path.LineTo(0.18f, 1);
                path.LineTo(0.25f, 0.75f);
                path.LineTo(0, 0.75f);
                path.Close();
            }),
            ShapeKind.RoundBubble => Unit(path =>
            {
                // An oval, left open between two points where the tail hangs.
                var oval = new SKRect(0, 0, 1, 0.82f);
                path.ArcTo(oval, 125, 335, true);
                path.LineTo(0.14f, 1);
                path.Close();
            }),
            ShapeKind.ThoughtCloud => Unit(Cloud),
            ShapeKind.Heart => Unit(path =>
            {
                path.MoveTo(0.5f, 0.22f);
                path.CubicTo(0.62f, -0.08f, 1, -0.04f, 1, 0.32f);
                path.CubicTo(1, 0.58f, 0.72f, 0.74f, 0.5f, 1);
                path.CubicTo(0.28f, 0.74f, 0, 0.58f, 0, 0.32f);
                path.CubicTo(0, -0.04f, 0.38f, -0.08f, 0.5f, 0.22f);
                path.Close();
            }),
            ShapeKind.Plus => Polygon(
                (0.33, 0), (0.67, 0), (0.67, 0.33), (1, 0.33), (1, 0.67), (0.67, 0.67),
                (0.67, 1), (0.33, 1), (0.33, 0.67), (0, 0.67), (0, 0.33), (0.33, 0.33)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        // Shapes given in other units are stretched until their own bounds fill the box.
        if (kind is not (ShapeKind.Rectangle or ShapeKind.RoundedRectangle or ShapeKind.Ellipse))
        {
            var own = path.TightBounds;
            var fit = SKMatrix.CreateScale(width / own.Width, height / own.Height)
                .PreConcat(SKMatrix.CreateTranslation(-own.Left, -own.Top));
            path.Transform(fit);
        }
        path.Offset(-width / 2, -height / 2);
        return path;
    }

    private static SKPath Box(Action<SKPath> draw)
    {
        var path = new SKPath();
        draw(path);
        return path;
    }

    /// <summary>A path drawn in a square of side 100, so that arcs keep their precision.</summary>
    private static SKPath Unit(Action<SKPath> draw)
    {
        var path = Box(draw);
        path.Transform(SKMatrix.CreateScale(100, 100));
        return path;
    }

    private static SKPath Polygon(params (double X, double Y)[] points)
    {
        var path = new SKPath();
        path.AddPoly([.. points.Select(p => new SKPoint((float)p.X * 100, (float)p.Y * 100))], true);
        return path;
    }

    /// <summary>A regular polygon, or a star when the inner radius is below 1.</summary>
    private static SKPath Regular(int corners, double inner, double turn = 0)
    {
        int count = inner < 1 ? corners * 2 : corners;
        return Polygon([.. Enumerable.Range(0, count).Select(i =>
        {
            double angle = turn - Math.PI / 2 + i * 2 * Math.PI / count;
            double radius = inner < 1 && i % 2 == 1 ? inner : 1;
            return (radius * Math.Cos(angle), radius * Math.Sin(angle));
        })]);
    }

    private static SKPath Arrow(Func<(double X, double Y), (double X, double Y)> aim)
    {
        (double, double)[] right =
            [(0, 0.28), (0.55, 0.28), (0.55, 0), (1, 0.5), (0.55, 1), (0.55, 0.72), (0, 0.72)];
        return Polygon([.. right.Select(aim)]);
    }

    /// <summary>A ring of bulges around an oval.</summary>
    private static void Cloud(SKPath path)
    {
        const int Bulges = 9;
        SKPoint At(double angle, double radius) =>
            new((float)(0.5 + radius * Math.Cos(angle)), (float)(0.5 + radius * Math.Sin(angle)));

        path.MoveTo(At(0, 0.4));
        for (int i = 0; i < Bulges; i++)
        {
            double from = i * 2 * Math.PI / Bulges, to = (i + 1) * 2 * Math.PI / Bulges;
            path.CubicTo(At(from, 0.54), At(to, 0.54), At(to, 0.4));
        }
        path.Close();
    }
}
