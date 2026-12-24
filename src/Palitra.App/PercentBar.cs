using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Palitra.App;

/// <summary>A box filled in blue up to its value, with the percentage written inside. Click or drag to set it.</summary>
public sealed class PercentBar : Control
{
    private readonly double _min, _max;
    private bool _held;

    public PercentBar(double value, double min, double max)
    {
        (Value, _min, _max) = (value, min, max);
        (Width, Height) = (110, 20);
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public double Value { get; private set; }
    public event Action<double>? Changed;

    public void Set(double value)
    {
        value = Math.Clamp(Math.Round(value), _min, _max);
        if (value == Value) return;
        Value = value;
        InvalidateVisual();
        Changed?.Invoke(value);
    }

    private void SetAt(PointerEventArgs e) => Set(_min + (_max - _min) * (e.GetPosition(this).X - 1) / (Bounds.Width - 2));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _held = true;
        e.Handled = true;
        SetAt(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_held) SetAt(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) => _held = false;
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) => _held = false;

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        Set(Value + Math.Sign(e.Delta.Y));
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        var box = new Rect(Bounds.Size).Deflate(.5);
        context.DrawRectangle(Palette.Brush(this, "Field"), new Pen(Palette.Brush(this, "FieldLine"), 1), box);
        var filled = new Rect(1, 1, (Bounds.Width - 2) * (Value - _min) / (_max - _min), Bounds.Height - 2);
        context.FillRectangle(Palette.Brush(this, "Accent"), filled);
        // Written twice, so that the text stays readable where the blue ends inside it.
        void Write(IBrush brush)
        {
            var text = new FormattedText($"{Value:0}%", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(TextElementFont), 12, brush);
            context.DrawText(text, new Point(4, (Bounds.Height - text.Height) / 2));
        }
        Write(Palette.Brush(this, "Ink"));
        using (context.PushClip(filled)) Write(Brushes.White);
    }

    private FontFamily TextElementFont => GetValue(Avalonia.Controls.Documents.TextElement.FontFamilyProperty);
}
