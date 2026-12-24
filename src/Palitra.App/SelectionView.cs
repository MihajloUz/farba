using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Palitra.Core;

namespace Palitra.App;

/// <summary>
/// The selection above the canvas: a border of black and white dashes that keeps moving, and a
/// blue tint inside while a selection tool is active. Apart from the canvas, so that the moving
/// border does not draw the picture again.
/// </summary>
public sealed class SelectionView : Control
{
    private const double Dash = 4;
    private readonly CanvasView _canvas;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private Window? _window;
    private int _step;
    private object? _tintFor;
    private Bitmap? _tint;

    public SelectionView(CanvasView canvas)
    {
        _canvas = canvas;
        (IsHitTestVisible, ClipToBounds) = (false, true);
        _timer.Tick += (_, _) =>
        {
            _step = (_step + 1) % (int)(Dash * 2);
            InvalidateVisual();
        };
        canvas.SelectionShown += Update;
    }

    /// <summary>True while the border moves.</summary>
    public bool Moving => _timer.IsEnabled;
    public bool Tinted => _canvas.ToolId.StartsWith("select-", StringComparison.Ordinal) || _canvas.ToolId is "magic-wand" or "move-selection";

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window is not null) _window.PropertyChanged += OnWindow;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_window is not null) _window.PropertyChanged -= OnWindow;
        _window = null;
        _timer.Stop();
    }

    private void OnWindow(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowBase.IsActiveProperty) Update();
    }

    /// <summary>The border rests while another program is in front, to leave the computer to it.</summary>
    private void Update()
    {
        _timer.IsEnabled = _window is { IsActive: true } && _canvas.SelectionEdges.Count > 0;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_canvas.Tab is not { } tab || _canvas.HidesSelection) return;
        var edges = _canvas.SelectionEdges;
        if (edges.Count == 0) return;
        var view = tab.View;

        if (Tinted)
        {
            var b = tab.Document.Selection.Bounds;
            var area = new Rect(view.ToView(new Point(b.X, b.Y)), new Size(b.Width, b.Height) * view.Zoom);
            // Only a plain rectangle has four edges.
            if (edges.Count == 4) context.FillRectangle(new SolidColorBrush(Blue), area);
            else
                using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = view.Zoom >= 1 ? BitmapInterpolationMode.None : BitmapInterpolationMode.LowQuality }))
                    context.DrawImage(Tint(tab.Document.Selection, edges), area);
        }

        if (!ReferenceEquals(_loopsFor, edges)) (_loopsFor, _loops) = (edges, Outline.Loops(edges));
        var line = new StreamGeometry();
        using (var pen = line.Open())
            foreach (var loop in _loops)
            {
                // On whole pixels, so that the line stays one pixel wide and sharp.
                pen.BeginFigure(Sharp(view.ToView(new Point(loop[0].X, loop[0].Y))), false);
                foreach (var (x, y) in loop.Skip(1)) pen.LineTo(Sharp(view.ToView(new Point(x, y))));
                pen.EndFigure(true);
            }
        using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
        {
            context.DrawGeometry(null, White, line);
            context.DrawGeometry(null, Marching[_step], line);
        }
    }

    private object? _loopsFor;
    private List<List<(int X, int Y)>> _loops = [];
    private static readonly Pen White = new(Brushes.White, 1);
    private static readonly Pen[] Marching =
        [.. Enumerable.Range(0, (int)(Dash * 2)).Select(step => new Pen(Brushes.Black, 1, new DashStyle([Dash, Dash], -step)))];

    private static readonly Color Blue = Color.FromArgb(56, 0, 120, 215);

    private static Point Sharp(Point p) => new(Math.Floor(p.X) + .5, Math.Floor(p.Y) + .5);

    /// <summary>Follows the coverage of each pixel, soft edges included. Made again only for a new selection.</summary>
    private Bitmap Tint(Selection selection, object edges)
    {
        if (_tint is not null && ReferenceEquals(_tintFor, edges)) return _tint;
        var b = selection.Bounds;
        var surface = new Surface(b.Width, b.Height);
        for (var y = 0; y < b.Height; y++)
        {
            var row = surface.Row(y);
            for (var x = 0; x < b.Width; x++)
                row[x] = new Bgra(Blue.B, Blue.G, Blue.R, (byte)(selection.Coverage(b.X + x, b.Y + y) * Blue.A / 255));
        }
        _tint?.Dispose();
        _tintFor = edges;
        return _tint = Bitmaps.FromSurface(surface);
    }
}
