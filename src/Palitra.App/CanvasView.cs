using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Palitra.Core;

namespace Palitra.App;

/// <summary>Draws the image and turns pointer input into zoom, pan or tool calls.</summary>
public sealed class CanvasView : Control
{
    private const int TileSize = 512;

    private readonly IImageOps _ops;
    private readonly Dictionary<(int X, int Y), WriteableBitmap> _tiles = [];
    private ImageTab? _tab;
    private Point _last;
    private Point? _zoomStart;
    private bool _panning;
    private MouseButton _stroke = MouseButton.None;

    public CanvasView(IImageOps ops)
    {
        _ops = ops;
        ClipToBounds = true;
        Focusable = true;
    }

    public ITool? Tool { get; set; }
    public string ToolId { get; set; } = "";
    public bool SpaceHeld { get; set; }
    public bool PixelGrid { get; set; }
    public bool Stroking => _stroke != MouseButton.None;

    public event Action<Point?>? PointerAt;
    public event Action? ViewChanged;
    public event Action? StrokeEnded;

    public ImageTab? Tab
    {
        get => _tab;
        set
        {
            if (_tab == value) return;
            if (_tab is not null) _tab.Invalidated -= InvalidateVisual;
            _tab = value;
            _tiles.Clear();
            if (_tab is null) return;
            _tab.Invalidated += InvalidateVisual;
            _tab.Invalidate(_tab.Whole);
            Place();
        }
    }

    private Size ImageSize => new(_tab!.Document.Width, _tab.Document.Height);
    private Point Middle => new(Bounds.Width / 2, Bounds.Height / 2);

    public void Invalidate(RectI area) => _tab?.Invalidate(area);

    /// <summary>Composites the changed area and uploads the tiles it touches.</summary>
    public void Refresh()
    {
        if (_tab is null) return;
        var area = _tab.Compose(_ops);
        if (area.IsEmpty) return;
        var image = _tab.Whole;
        for (var ty = area.Y / TileSize; ty <= (area.Y + area.Height - 1) / TileSize; ty++)
            for (var tx = area.X / TileSize; tx <= (area.X + area.Width - 1) / TileSize; tx++)
            {
                var rect = new RectI(tx * TileSize, ty * TileSize, TileSize, TileSize).Intersect(image);
                if (!_tiles.TryGetValue((tx, ty), out var tile)
                    || tile.PixelSize != new PixelSize(rect.Width, rect.Height))
                    _tiles[(tx, ty)] = tile = Bitmaps.Create(rect.Width, rect.Height);
                Bitmaps.Write(tile, _tab.Composite, rect.X, rect.Y);
            }
    }

    private void Place()
    {
        if (_tab is null || _tab.Placed || Bounds.Width <= 0) return;
        _tab.View.Fit(ImageSize, Bounds.Size);
        _tab.Placed = true;
        Changed();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Place();
    }

    private void Changed()
    {
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    public void ZoomBy(int direction)
    {
        _tab?.View.Step(Middle, direction);
        Changed();
    }

    public void ZoomTo(double zoom)
    {
        _tab?.View.ZoomAt(Middle, zoom);
        Changed();
    }

    private (double Zoom, Point Offset)? _beforeFit;

    /// <summary>Fits the image to the window. A second call returns to the earlier zoom.</summary>
    public void ToggleFit()
    {
        if (_tab is null) return;
        var view = _tab.View;
        var fitted = new Viewport();
        fitted.Fit(ImageSize, Bounds.Size);
        if (_beforeFit is { } before && view.Zoom == fitted.Zoom)
        {
            view.Zoom = before.Zoom;
            view.Center(ImageSize, Bounds.Size);
            _beforeFit = null;
        }
        else
        {
            _beforeFit = (view.Zoom, view.Offset);
            view.Fit(ImageSize, Bounds.Size);
        }
        Changed();
    }

    public void ZoomToRect(Rect image)
    {
        if (_tab is null || image.Width < 1 || image.Height < 1) return;
        var view = _tab.View;
        view.ZoomAt(default, Math.Min(Bounds.Width / image.Width, Bounds.Height / image.Height));
        view.Offset = Middle - image.Center * view.Zoom;
        Changed();
    }

    public void Scroll(double dx, double dy)
    {
        if (_tab is null) return;
        _tab.View.Offset += new Point(dx, dy);
        Changed();
    }

    public void ShowImagePoint(Point image, Point at)
    {
        if (_tab is null) return;
        _tab.View.Offset = at - image * _tab.View.Zoom;
        Changed();
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Palette.Brush(this, "Workspace"), new Rect(Bounds.Size));
        if (_tab is null) return;
        Refresh();

        var view = _tab.View;
        var image = new Rect(view.Offset, ImageSize * view.Zoom);
        var visible = image.Intersect(new Rect(Bounds.Size));
        context.DrawRectangle(null, new Pen(Palette.Brush(this, "Line"), 1), image.Inflate(1));
        DrawCheckerboard(context, visible);

        var interpolation = view.Zoom >= 1 ? BitmapInterpolationMode.None : BitmapInterpolationMode.MediumQuality;
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = interpolation, EdgeMode = EdgeMode.Aliased }))
            foreach (var ((tx, ty), tile) in _tiles)
            {
                var size = tile.PixelSize;
                var target = new Rect(
                    view.ToView(new Point(tx * TileSize, ty * TileSize)),
                    new Size(size.Width, size.Height) * view.Zoom);
                if (target.Intersects(visible)) context.DrawImage(tile, target);
            }

        if (PixelGrid && view.Zoom >= 2) DrawGrid(context, visible);
        if (_zoomStart is { } start)
            context.DrawRectangle(null, new Pen(Palette.Brush(this, "Accent"), 1), new Rect(start, _last).Normalize());
    }

    private static void DrawCheckerboard(DrawingContext context, Rect area)
    {
        const int cell = 8;
        context.FillRectangle(Brushes.White, area);
        var shade = new SolidColorBrush(Color.FromRgb(204, 204, 204));
        using var clip = context.PushClip(area);
        var row = 0;
        for (var y = area.Top; y < area.Bottom; y += cell, row++)
            for (var x = area.Left + row % 2 * cell; x < area.Right; x += cell * 2)
                context.FillRectangle(shade, new Rect(x, y, cell, cell));
    }

    private void DrawGrid(DrawingContext context, Rect visible)
    {
        var view = _tab!.View;
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(110, 128, 128, 128)), 1);
        var first = view.ToImage(visible.TopLeft);
        for (var x = Math.Ceiling(first.X); view.ToView(new Point(x, 0)).X <= visible.Right; x++)
        {
            var vx = view.ToView(new Point(x, 0)).X;
            context.DrawLine(pen, new Point(vx, visible.Top), new Point(vx, visible.Bottom));
        }
        for (var y = Math.Ceiling(first.Y); view.ToView(new Point(0, y)).Y <= visible.Bottom; y++)
        {
            var vy = view.ToView(new Point(0, y)).Y;
            context.DrawLine(pen, new Point(visible.Left, vy), new Point(visible.Right, vy));
        }
    }

    private ToolInput Input(PointerEventArgs e, bool secondary, int clicks = 1)
    {
        var point = e.GetCurrentPoint(this);
        var image = _tab!.View.ToImage(point.Position);
        var keys = e.KeyModifiers;
        return new ToolInput(image.X, image.Y, secondary,
            keys.HasFlag(KeyModifiers.Control), keys.HasFlag(KeyModifiers.Shift), keys.HasFlag(KeyModifiers.Alt),
            point.Properties.Pressure, clicks);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_tab is null || Stroking || _panning) return;
        Focus();
        var point = e.GetCurrentPoint(this);
        _last = point.Position;
        var button = point.Properties.PointerUpdateKind.GetMouseButton();

        if (button == MouseButton.Middle || SpaceHeld || ToolId == "pan") _panning = true;
        else if (button is not (MouseButton.Left or MouseButton.Right)) return;
        else if (ToolId == "zoom")
        {
            _zoomStart = point.Position;
            _stroke = button;
        }
        else if (Tool is not null)
        {
            _stroke = button;
            Tool.PointerDown(Input(e, button == MouseButton.Right, e.ClickCount));
        }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_tab is null) return;
        var position = e.GetPosition(this);
        PointerAt?.Invoke(_tab.View.ToImage(position));
        var delta = position - _last;
        _last = position;

        if (_panning) Scroll(delta.X, delta.Y);
        else if (_zoomStart is not null) InvalidateVisual();
        else if (Stroking) Tool?.PointerMove(Input(e, _stroke == MouseButton.Right));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var button = e.InitialPressMouseButton;
        if (_panning)
        {
            _panning = false;
            return;
        }
        if (_tab is null || button != _stroke) return;
        _stroke = MouseButton.None;

        if (_zoomStart is { } start)
        {
            _zoomStart = null;
            var end = e.GetPosition(this);
            var drag = new Rect(start, end).Normalize();
            if (drag.Width > 4 && drag.Height > 4)
                ZoomToRect(new Rect(_tab.View.ToImage(drag.TopLeft), _tab.View.ToImage(drag.BottomRight)));
            else
            {
                _tab.View.Step(end, button == MouseButton.Left ? 1 : -1);
                Changed();
            }
            return;
        }
        Tool?.PointerUp(Input(e, button == MouseButton.Right));
        StrokeEnded?.Invoke();
    }

    /// <summary>Drops a stroke or live edit. Returns true if there was one.</summary>
    public bool CancelEdit()
    {
        if (Tool is null || !(Stroking || Tool.HasLiveEdit)) return false;
        _stroke = MouseButton.None;
        Tool.Cancel();
        return true;
    }

    /// <summary>Commits whatever the tool still has open. A stroke in progress is dropped.</summary>
    public void FinishEdit()
    {
        if (Stroking) CancelEdit();
        else Tool?.Finish();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        PointerAt?.Invoke(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_tab is null || e.Delta == default) return;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            _tab.View.Step(e.GetPosition(this), e.Delta.Y > 0 ? 1 : -1);
            Changed();
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            Scroll((e.Delta.Y + e.Delta.X) * 60, 0);
        else
            Scroll(e.Delta.X * 60, e.Delta.Y * 60);
        e.Handled = true;
    }
}
