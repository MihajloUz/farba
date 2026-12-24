using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Palitra.Core;

namespace Palitra.App;

/// <summary>Shared drawing for the parts of the Colors window.</summary>
internal static class ColorDraw
{
    public static Color Of(Bgra c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    /// <summary>The squares that show through a color which is not opaque.</summary>
    public static void Checker(DrawingContext context, Rect area, double cell = 4)
    {
        context.FillRectangle(Brushes.White, area);
        using var clip = context.PushClip(area);
        var row = 0;
        for (var y = area.Top; y < area.Bottom; y += cell, row++)
            for (var x = area.Left + row % 2 * cell; x < area.Right; x += cell * 2)
                context.FillRectangle(Brushes.LightGray, new Rect(x, y, cell, cell));
    }

    public static StreamGeometry Triangle(Point a, Point b, Point c)
    {
        var shape = new StreamGeometry();
        using var g = shape.Open();
        g.BeginFigure(a, true);
        g.LineTo(b);
        g.LineTo(c);
        g.EndFigure(true);
        return shape;
    }
}

/// <summary>A small control that is clicked and draws itself.</summary>
internal sealed class Glyph : Control
{
    private readonly Action<DrawingContext, Glyph> _draw;

    public Glyph(string name, string tip, double width, double height,
        Action<DrawingContext, Glyph> draw, Action<MouseButton> click)
    {
        (Name, Width, Height, _draw) = (name, width, height, draw);
        if (tip.Length > 0) ToolTip.SetTip(this, tip);
        PointerPressed += (_, e) =>
        {
            var button = e.GetCurrentPoint(this).Properties.PointerUpdateKind.GetMouseButton();
            if (button is MouseButton.Left or MouseButton.Right) click(button);
            e.Handled = true;
        };
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        // Without a fill only the drawn pixels could be clicked.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        _draw(context, this);
    }
}

/// <summary>A bar showing what each value would give, with a marker below the current one.</summary>
internal sealed class GradientBar : Control
{
    private readonly int _max;
    private readonly bool _checker;
    private IBrush _fill = Brushes.Transparent;
    private int _value;
    private bool _dragging;

    public GradientBar(string name, int max, double width, bool checker = false)
    {
        (Name, _max, _checker, Width, Height) = (name, max, checker, width, 17);
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public event Action<int>? Picked;

    public void Show(int value, params Color[] colors)
    {
        _value = value;
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        };
        for (var i = 0; i < colors.Length; i++)
            fill.GradientStops.Add(new GradientStop(colors[i], i / (colors.Length - 1.0)));
        _fill = fill;
        InvalidateVisual();
    }

    private void Choose(PointerEventArgs e) =>
        Picked?.Invoke((int)Math.Round(Math.Clamp(e.GetPosition(this).X / Bounds.Width, 0, 1) * _max));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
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
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var bar = new Rect(0, 0, Bounds.Width, 11);
        if (_checker) ColorDraw.Checker(context, bar);
        context.FillRectangle(_fill, bar);
        var x = Math.Clamp(Bounds.Width * _value / _max, 0, Bounds.Width);
        context.DrawGeometry(Palette.Brush(this, "Ink"), null,
            ColorDraw.Triangle(new Point(x, 11), new Point(x + 4, 17), new Point(x - 4, 17)));
    }
}

/// <summary>A narrow box for a whole number, with arrows beside it.</summary>
internal sealed class NumberBox : Border
{
    private readonly TextBox _box;
    private readonly int _max;
    private int _value;
    private bool _syncing;
    private bool _typing;

    public NumberBox(string name, int max)
    {
        _max = max;
        (Width, Height, BorderThickness) = (57, 20, new Thickness(1));
        this.Paint(BorderBrushProperty, "Line").Paint(BackgroundProperty, "Panel");
        _box = Field(name, 3);
        _box.TextAlignment = TextAlignment.Right;
        _box.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || _syncing) return;
            if (!int.TryParse(_box.Text, out var typed) || typed < 0 || typed > _max) return;
            // What is being typed is left alone; "2" must survive on the way to "200".
            _typing = true;
            _value = typed;
            Changed?.Invoke(typed);
            _typing = false;
        };
        _box.LostFocus += (_, _) => Show(_value);

        var arrows = new StackPanel { Children = { Arrow(name + "up", 1), Arrow(name + "down", -1) } };
        DockPanel.SetDock(arrows, Dock.Right);
        Child = new DockPanel { Children = { arrows, _box } };
    }

    public event Action<int>? Changed;

    /// <summary>A text field that fits a row of the Colors window.</summary>
    public static TextBox Field(string name, int length) => new()
    {
        Name = name, MaxLength = length, FontSize = 12, MinHeight = 0, MinWidth = 0,
        Padding = new Thickness(3, 0), BorderThickness = default, Background = Brushes.Transparent,
        VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
    };

    private Glyph Arrow(string name, int step) => new(name, "", 14, 9,
        (context, glyph) => context.DrawGeometry(Palette.Brush(glyph, "Ink"), null, step > 0
            ? ColorDraw.Triangle(new Point(4, 6), new Point(10, 6), new Point(7, 3))
            : ColorDraw.Triangle(new Point(4, 3), new Point(10, 3), new Point(7, 6))),
        _ =>
        {
            var next = Math.Clamp(_value + step, 0, _max);
            if (next != _value) Changed?.Invoke(next);
        });

    public void Show(int value)
    {
        _value = value;
        if (_typing) return;
        _syncing = true;
        _box.Text = value.ToString();
        _syncing = false;
    }
}

/// <summary>The palette cells, sixteen to a row.</summary>
internal sealed class PaletteStrip : Control
{
    private const double Cell = 12;
    private int _rows = 2;

    public PaletteStrip()
    {
        Width = ColorPalette.Columns * Cell;
        Rows = 2;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public Bgra[] Colors { get; set; } = ColorPalette.Default();
    public event Action<int, MouseButton>? Picked;

    public int Rows
    {
        set
        {
            (_rows, Height) = (value, value * Cell);
            InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p = e.GetPosition(this);
        var button = e.GetCurrentPoint(this).Properties.PointerUpdateKind.GetMouseButton();
        var (column, row) = ((int)(p.X / Cell), (int)(p.Y / Cell));
        if (button is MouseButton.Left or MouseButton.Right
            && column is >= 0 and < ColorPalette.Columns && row >= 0 && row < _rows)
            Picked?.Invoke(row * ColorPalette.Columns + column, button);
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        var edge = new Pen(Palette.Brush(this, "Line"), 1);
        for (var i = 0; i < _rows * ColorPalette.Columns; i++)
        {
            var cell = new Rect(i % ColorPalette.Columns * Cell, i / ColorPalette.Columns * Cell, Cell, Cell);
            var inside = cell.Deflate(1);
            if (Colors[i].A < 255) ColorDraw.Checker(context, inside, 5);
            context.FillRectangle(new SolidColorBrush(ColorDraw.Of(Colors[i])), inside);
            context.DrawRectangle(null, edge, cell.Deflate(.5));
        }
    }
}
