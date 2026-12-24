using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Palitra.Core;

namespace Palitra.App;

/// <summary>Hue clockwise around the circle from red on the right, saturation from the center, always shown at full brightness.</summary>
public sealed class ColorWheel : Control
{
    private const int Size = 144;
    private const double Radius = 70;
    private WriteableBitmap? _wheel;
    private bool _other;
    private bool _dragging;
    private HsvColor _marked;

    public ColorWheel() => (Width, Height) = (Size, Size);

    public Func<bool, HsvColor> Current { get; set; } = _ => new HsvColor(1, 0, 0, 1);
    /// <summary>The picked color and whether the right button picked it.</summary>
    public event Action<HsvColor, bool>? Picked;

    /// <summary>The color the ring is drawn around.</summary>
    public HsvColor Marked
    {
        set
        {
            _marked = value;
            InvalidateVisual();
        }
    }

    /// <summary>
    /// The hue (degrees) and saturation for a point, x and y in -1..1.
    /// Ctrl keeps saturation, Alt keeps hue, Shift snaps to 15 degree spokes.
    /// </summary>
    public static (double Hue, double Saturation) Pick(
        double x, double y, HsvColor from, KeyModifiers keys)
    {
        var hue = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
        var saturation = Math.Min(1, Math.Sqrt(x * x + y * y));
        var ctrl = keys.HasFlag(KeyModifiers.Control);
        var shift = keys.HasFlag(KeyModifiers.Shift);
        if (shift) hue = Math.Round(hue / 15) * 15 % 360;
        if (ctrl) saturation = from.S;
        else if (keys.HasFlag(KeyModifiers.Alt)) hue = from.H;
        return (hue, saturation);
    }

    private void Choose(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        var from = Current(_other);
        var (hue, saturation) = Pick((p.X - Size / 2) / Radius, (p.Y - Size / 2) / Radius, from, e.KeyModifiers);
        // A black color would make every pick black, so picking on the wheel restores full brightness.
        Picked?.Invoke(new HsvColor(1, hue, saturation, from.V < .05 ? 1 : from.V), _other);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _other = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;
        _dragging = true;
        Choose(e);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_dragging) Choose(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) => _dragging = false;

    public override void Render(DrawingContext context)
    {
        _wheel ??= Draw();
        context.DrawImage(_wheel, new Rect(Bounds.Size));
        var angle = _marked.H * Math.PI / 180;
        var at = new Point(Size / 2 + Math.Cos(angle) * _marked.S * Radius,
            Size / 2 + Math.Sin(angle) * _marked.S * Radius);
        context.DrawEllipse(null, new Pen(Brushes.White, 1), at, 5, 5);
        context.DrawEllipse(null, new Pen(Brushes.Black, 1), at, 4, 4);
    }

    private static WriteableBitmap Draw()
    {
        var surface = new Surface(Size, Size);
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                double dx = (x + .5 - Size / 2) / Radius, dy = (y + .5 - Size / 2) / Radius;
                var distance = Math.Sqrt(dx * dx + dy * dy);
                var alpha = Math.Clamp((1 - distance) * Radius + .5, 0, 1);
                if (alpha <= 0) continue;
                var rgb = new HsvColor(1, (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360,
                    Math.Min(1, distance), 1).ToRgb();
                surface[x, y] = new Bgra(rgb.B, rgb.G, rgb.R, (byte)(alpha * 255));
            }
        return Bitmaps.FromSurface(surface);
    }
}
