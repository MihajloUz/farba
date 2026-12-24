using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Palitra.App;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>A small window that floats over the canvas and can be dragged by its title.</summary>
public sealed class FloatingPanel : Border
{
    public const double Gap = 6;
    public Corner Corner { get; }
    private readonly double _height;
    /// <summary>Only this part turns see-through: the colors and pictures in a panel have to stay true.</summary>
    private readonly Border _back = new();
    private bool _moved;
    private bool _covers;
    private Point? _grab;

    /// <param name="height">The usual height. Zero takes the height of the body.</param>
    public FloatingPanel(string title, Corner corner, Control body, double height = 0, double width = double.NaN)
    {
        Corner = corner;
        _height = height;
        if (height > 0) Height = height;
        Width = width;
        BorderThickness = new Thickness(1);
        BoxShadow = BoxShadows.Parse("0 2 10 1 #80000000");
        this.Paint(BorderBrushProperty, "Line");
        _back.Paint(BackgroundProperty, "Panel");

        var close = new Button
        {
            Classes = { "red" }, Width = 19, Height = 19, MinHeight = 0, Padding = default, Focusable = false,
            Margin = new Thickness(0, 0, 1, 0),
            Content = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M0,0L6,6M6,0L0,6"), Stroke = Brushes.White, StrokeThickness = 1.6,
            },
        };
        ToolTip.SetTip(close, "Close");
        close.Click += (_, _) => IsVisible = false;
        DockPanel.SetDock(close, Dock.Right);
        var head = new DockPanel
        {
            Children =
            {
                close,
                new TextBlock
                {
                    Text = title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 2, 0),
                },
            },
        };
        var bar = new Border { Child = head, Height = 29 }.Paint(BackgroundProperty, "PanelHead");
        bar.PointerPressed += (_, e) => _grab = e.GetPosition(this);
        bar.PointerReleased += (_, _) => _grab = null;
        bar.PointerMoved += (_, e) =>
        {
            if (_grab is not { } grab || Parent is not Visual parent) return;
            _moved = true;
            MoveTo(e.GetPosition(parent) - grab);
        };
        PointerEntered += (_, _) => Fade();
        PointerExited += (_, _) => Fade();

        DockPanel.SetDock(bar, Dock.Top);
        Child = new Panel { Children = { _back, new DockPanel { Children = { bar, body } } } };
    }

    public event Action? Moved;

    /// <summary>True while the picture lies behind. The panel is then see-through until pointed at.</summary>
    public bool Covers
    {
        set
        {
            _covers = value;
            Fade();
        }
    }

    private void Fade() => _back.Opacity = _covers && !IsPointerOver ? .8 : 1;

    private Size Area => Parent is Visual v ? v.Bounds.Size : default;
    public Rect Frame => new(Canvas.GetLeft(this), Canvas.GetTop(this), Bounds.Width, Bounds.Height);

    private void MoveTo(Point p)
    {
        // At least the title bar stays reachable.
        Canvas.SetLeft(this, Math.Clamp(p.X, 0, Math.Max(0, Area.Width - Bounds.Width)));
        Canvas.SetTop(this, Math.Clamp(p.Y, 0, Math.Max(0, Area.Height - 30)));
        Moved?.Invoke();
    }

    /// <summary>Two panels share each side, so a tall one gives way in a low window.</summary>
    public void FitHeight(double available)
    {
        if (_height > 0) Height = Math.Clamp(available, 110, _height);
    }

    public void Place()
    {
        if (Area.Width <= 0 || Bounds.Width <= 0) return;
        if (_moved)
        {
            MoveTo(new Point(Canvas.GetLeft(this), Canvas.GetTop(this)));
            return;
        }
        var left = Corner is Corner.TopLeft or Corner.BottomLeft ? Gap : Area.Width - Bounds.Width - Gap;
        var top = Corner is Corner.TopLeft or Corner.TopRight ? Gap : Area.Height - Bounds.Height - Gap;
        MoveTo(new Point(left, top));
    }

    public void Reset()
    {
        _moved = false;
        IsVisible = true;
        Place();
    }
}
