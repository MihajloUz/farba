using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Palitra.App;

public enum Unit { Pixels, Inches, Centimeters }

public static class Units
{
    /// <summary>Pictures carry no print size in the app, so an inch is the usual 96 pixels.</summary>
    public static double Pixels(this Unit unit) => unit switch { Unit.Inches => 96, Unit.Centimeters => 96 / 2.54, _ => 1 };

    public static string Short(this Unit unit) => unit switch { Unit.Inches => "in", Unit.Centimeters => "cm", _ => "px" };

    public static string Show(this Unit unit, double pixels) => unit == Unit.Pixels
        ? Math.Floor(pixels).ToString(CultureInfo.InvariantCulture)
        : (pixels / unit.Pixels()).ToString("0.00", CultureInfo.InvariantCulture);
}

/// <summary>A scale along the top or the left of the canvas, with a mark at the mouse.</summary>
public sealed class Ruler : Control
{
    public const double Thickness = 17;
    private readonly bool _upright;
    private readonly CanvasView _canvas;
    private Unit _unit;
    private double? _mouse;

    public Ruler(CanvasView canvas, bool upright)
    {
        (_canvas, _upright, ClipToBounds) = (canvas, upright, true);
        if (upright) Width = Thickness;
        else Height = Thickness;
        canvas.ViewChanged += InvalidateVisual;
        canvas.PointerAt += p =>
        {
            if (!IsVisible) return;
            _mouse = p is { } at ? upright ? at.Y : at.X : null;
            InvalidateVisual();
        };
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public Unit Unit
    {
        set
        {
            _unit = value;
            InvalidateVisual();
        }
    }

    /// <summary>The distance between numbers, in units, that leaves about 50 screen pixels between them.</summary>
    public static double Step(double screenPixelsPerUnit)
    {
        var least = 50 / screenPixelsPerUnit;
        var power = Math.Pow(10, Math.Floor(Math.Log10(least)));
        foreach (var factor in new[] { 1, 2, 5 })
            if (power * factor >= least * .9999) return power * factor;
        return power * 10;
    }

    public override void Render(DrawingContext context)
    {
        var length = _upright ? Bounds.Height : Bounds.Width;
        context.FillRectangle(Palette.Brush(this, "Chrome"), new Rect(Bounds.Size));
        var pen = new Pen(Palette.Brush(this, "Muted"), 1);
        void Mark(double at, double size, Pen with) => context.DrawLine(with,
            _upright ? new Point(Thickness - size, at) : new Point(at, Thickness - size),
            _upright ? new Point(Thickness, at) : new Point(at, Thickness));

        if (_canvas.Tab is { } tab)
        {
            var scale = tab.View.Zoom * _unit.Pixels();
            var start = _upright ? tab.View.Offset.Y : tab.View.Offset.X;
            var step = Step(scale);
            var small = _unit == Unit.Pixels ? Math.Max(1, step / 10) : step / 10;
            var count = (int)Math.Round(step / small);
            for (var i = (long)Math.Floor(-start / (step * scale)); start + i * step * scale < length; i++)
            {
                var at = Math.Round(start + i * step * scale) + .5;
                Mark(at, Thickness, pen);
                for (var j = 1; j < count; j++)
                    Mark(Math.Round(start + (i * step + j * small) * scale) + .5, j * 2 == count ? 6 : 3, pen);
                var text = new FormattedText((i * step).ToString("0.###", CultureInfo.InvariantCulture),
                    CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 9, Palette.Brush(this, "Ink"));
                if (_upright)
                {
                    // Read from bottom to top.
                    using var turned = context.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(0, at - 2));
                    context.DrawText(text, new Point(-text.Width, -1));
                }
                else context.DrawText(text, new Point(at + 2, -1));
            }
            if (_mouse is { } mouse)
                Mark(Math.Round(start + mouse * tab.View.Zoom) + .5, Thickness, new Pen(Palette.Brush(this, "Accent"), 1));
        }
        var edge = new Pen(Palette.Brush(this, "FrameLine"), 1);
        if (_upright) context.DrawLine(edge, new Point(Thickness - .5, 0), new Point(Thickness - .5, length));
        else context.DrawLine(edge, new Point(0, Thickness - .5), new Point(length, Thickness - .5));
    }
}
