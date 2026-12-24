using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Palitra.App;

/// <summary>
/// The new size of an image, typed in pixels or percent. The size is always worked out from
/// the original, so that rounding errors do not add up.
/// </summary>
internal sealed class ResizeForm : StackPanel
{
    // Above anything the app accepts, so that a field never shows less than what was worked out.
    // Sizes over the limit are refused with a message afterwards.
    private const int Unlimited = 100_000_000;

    private readonly int _originalWidth, _originalHeight;
    private int _width, _height;
    private bool _heightEditedLast, _writing;

    public ResizeForm(int width, int height)
    {
        (_originalWidth, _originalHeight) = (_width, _height) = (width, height);
        Spacing = 8;
        WidthField = Field();
        HeightField = Field();
        Pixels = new RadioButton { Content = "Pixels", IsChecked = true, GroupName = "unit" };
        Percent = new RadioButton { Content = "Percent", GroupName = "unit" };
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { Pixels, Percent } });
        Children.Add(Row("Width", WidthField));
        Children.Add(Row("Height", HeightField));
        Children.Add(Keep);
        Children.Add(Summary);
        Show(null);

        WidthField.ValueChanged += (_, _) => Edited(height: false);
        HeightField.ValueChanged += (_, _) => Edited(height: true);
        // A field left empty gets its number back when the cursor moves on.
        WidthField.LostFocus += (_, _) => Show(null);
        HeightField.LostFocus += (_, _) => Show(null);
        Keep.IsCheckedChanged += (_, _) =>
        {
            if (Keep.IsChecked != true) return;
            Follow(_heightEditedLast);
            Show(null);
        };
        Percent.IsCheckedChanged += (_, _) => Show(null);
    }

    public NumericUpDown WidthField { get; }
    public NumericUpDown HeightField { get; }
    public CheckBox Keep { get; } = new() { Content = "Keep proportions", IsChecked = true };
    public RadioButton Pixels { get; }
    public RadioButton Percent { get; }
    public TextBlock Summary { get; } = new();

    /// <summary>The size in pixels that the dialog shows.</summary>
    public (int Width, int Height) Result => (_width, _height);

    private bool InPercent => Percent.IsChecked == true;

    private static NumericUpDown Field() => new() { Width = 180, Increment = 1, Maximum = Unlimited };

    private static Control Row(string label, Control field) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 12,
        Children = { new TextBlock { Text = label, Width = 60, VerticalAlignment = VerticalAlignment.Center }, field },
    };

    private static int Whole(double value) => (int)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 1, Unlimited);

    private void Edited(bool height)
    {
        if (_writing) return;
        var field = height ? HeightField : WidthField;
        if (field.Value is not { } value) return;
        var original = height ? _originalHeight : _originalWidth;
        var pixels = Whole(InPercent ? original * (double)value / 100 : (double)value);
        _heightEditedLast = height;
        if (height) _height = pixels;
        else _width = pixels;

        if (Keep.IsChecked == true)
        {
            // In percent both sides take the same percentage.
            if (InPercent && height) _width = Whole(_originalWidth * (double)value / 100);
            else if (InPercent) _height = Whole(_originalHeight * (double)value / 100);
            else Follow(height);
        }
        // Never the field being typed in, which would move the cursor under the hand.
        Show(field);
    }

    /// <summary>Works out one side from the other.</summary>
    private void Follow(bool fromHeight)
    {
        if (fromHeight) _width = Whole((double)_originalWidth * _height / _originalHeight);
        else _height = Whole((double)_originalHeight * _width / _originalWidth);
    }

    private void Show(NumericUpDown? except)
    {
        _writing = true;
        foreach (var (field, pixels, original) in new[]
            { (WidthField, _width, _originalWidth), (HeightField, _height, _originalHeight) })
        {
            if (field == except) continue;
            field.FormatString = InPercent ? "0.##" : "0";
            field.Minimum = InPercent ? 0 : 1;
            var value = InPercent ? Math.Round(pixels * 100m / original, 2) : pixels;
            // Set through null, so that the text is rewritten even when the number is unchanged.
            field.Value = null;
            field.Value = value;
        }
        Summary.Text = $"New size: {_width} × {_height} pixels";
        _writing = false;
    }
}
