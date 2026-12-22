using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Palitra.Core;

namespace Palitra.App;

/// <summary>Hue around the circle, saturation from the center. Brightness comes from the current color.</summary>
public sealed class ColorWheel : Control
{
    private Avalonia.Media.Imaging.WriteableBitmap? _wheel;
    private bool _other;
    private bool _dragging;

    public ColorWheel() => (Width, Height) = (148, 148);

    public Func<bool, Bgra> Current { get; set; } = _ => new Bgra(0, 0, 0, 255);
    public event Action<Bgra, bool>? Picked;

    /// <summary>
    /// The hue (degrees) and saturation for a point, x and y in -1..1.
    /// Ctrl keeps saturation, Alt keeps hue, Shift snaps to 15 degree spokes.
    /// </summary>
    public static (double Hue, double Saturation) Pick(
        double x, double y, HsvColor from, KeyModifiers keys)
    {
        var hue = (Math.Atan2(-y, x) * 180 / Math.PI + 360) % 360;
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
        var color = Current(_other);
        var from = Color.FromRgb(color.R, color.G, color.B).ToHsv();
        var (hue, saturation) = Pick(p.X / Width * 2 - 1, p.Y / Height * 2 - 1, from, e.KeyModifiers);
        // A black color would make every pick black, so picking on the wheel restores full brightness.
        var rgb = new HsvColor(1, hue, saturation, from.V < .05 ? 1 : from.V).ToRgb();
        Picked?.Invoke(new Bgra(rgb.B, rgb.G, rgb.R, color.A), _other);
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
        _wheel ??= Draw(148);
        context.DrawImage(_wheel, new Rect(Bounds.Size));
    }

    private static Avalonia.Media.Imaging.WriteableBitmap Draw(int size)
    {
        var surface = new Surface(size, size);
        var radius = size / 2.0;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                double dx = (x + .5 - radius) / radius, dy = (y + .5 - radius) / radius;
                var distance = Math.Sqrt(dx * dx + dy * dy);
                var alpha = Math.Clamp((1 - distance) * radius, 0, 1);
                if (alpha <= 0) continue;
                var rgb = new HsvColor(1, (Math.Atan2(-dy, dx) * 180 / Math.PI + 360) % 360, distance, 1).ToRgb();
                surface[x, y] = new Bgra(rgb.B, rgb.G, rgb.R, (byte)(alpha * 255));
            }
        return Bitmaps.FromSurface(surface);
    }
}
