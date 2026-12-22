using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Palitra.App;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>A panel that floats over the canvas and can be dragged by its title.</summary>
public sealed class FloatingPanel : Border
{
    private const double Margin_ = 12;
    private readonly Corner _corner;
    private bool _moved;
    private Point? _grab;

    public FloatingPanel(string title, Corner corner, Control body)
    {
        _corner = corner;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        BoxShadow = BoxShadows.Parse("0 4 14 0 #40000000");
        ClipToBounds = true;
        this.Paint(BackgroundProperty, "Panel").Paint(BorderBrushProperty, "Line");

        var head = new DockPanel();
        var close = Icons.Button("close", "Hide", () => IsVisible = false, 10);
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        head.Children.Add(new TextBlock
        {
            Text = title, FontWeight = FontWeight.SemiBold, FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0),
        });
        var bar = new Border { Child = head, Cursor = new Cursor(StandardCursorType.SizeAll) }
            .Paint(BackgroundProperty, "PanelHead");
        bar.PointerPressed += (_, e) => _grab = e.GetPosition(this);
        bar.PointerReleased += (_, _) => _grab = null;
        bar.PointerMoved += (_, e) =>
        {
            if (_grab is not { } grab || Parent is not Visual parent) return;
            _moved = true;
            MoveTo(e.GetPosition(parent) - grab);
        };

        DockPanel.SetDock(bar, Dock.Top);
        Child = new DockPanel { Children = { bar, new Border { Child = body, Padding = new Thickness(6) } } };
    }

    private Size Area => Parent is Visual v ? v.Bounds.Size : default;

    private void MoveTo(Point p)
    {
        // At least the title bar stays reachable.
        Canvas.SetLeft(this, Math.Clamp(p.X, 0, Math.Max(0, Area.Width - Bounds.Width)));
        Canvas.SetTop(this, Math.Clamp(p.Y, 0, Math.Max(0, Area.Height - 30)));
    }

    public void Place()
    {
        if (Area.Width <= 0 || Bounds.Width <= 0) return;
        if (_moved)
        {
            MoveTo(new Point(Canvas.GetLeft(this), Canvas.GetTop(this)));
            return;
        }
        var left = _corner is Corner.TopLeft or Corner.BottomLeft ? Margin_ : Area.Width - Bounds.Width - Margin_;
        var top = _corner is Corner.TopLeft or Corner.TopRight ? Margin_ : Area.Height - Bounds.Height - Margin_;
        MoveTo(new Point(left, top));
    }

    public void Reset()
    {
        _moved = false;
        IsVisible = true;
        Place();
    }
}
