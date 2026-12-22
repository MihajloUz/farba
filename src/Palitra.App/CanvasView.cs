using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Palitra.Core;

namespace Palitra.App;

/// <summary>What a left drag would do where the mouse is.</summary>
public enum CanvasPointer
{
    Default, Move, Rotate, Pivot, ScaleLeft, ScaleRight, ScaleTop, ScaleBottom,
    ScaleTopLeft, ScaleTopRight, ScaleBottomLeft, ScaleBottomRight,
}

/// <summary>Draws the image and turns pointer input into zoom, pan or tool calls.</summary>
public sealed class CanvasView : Control
{
    private const int TileSize = 512;

    private readonly Dictionary<(int X, int Y), WriteableBitmap> _tiles = [];
    private ImageTab? _tab;
    private Point _last;
    private Point? _zoomStart;
    private bool _panning;
    private MouseButton _stroke = MouseButton.None;

    public CanvasView()
    {
        ClipToBounds = true;
        Focusable = true;
    }

    public ITool? Tool { get; set; }
    public CanvasPointer Pointer { get; private set; }
    public string ToolId { get; set; } = "";
    public bool SpaceHeld { get; set; }
    public bool PixelGrid { get; set; }
    public bool Stroking => _stroke != MouseButton.None;

    public event Action<Point?>? PointerAt;
    public event Action? ViewChanged;
    public event Action? StrokeEnded;
    /// <summary>Raised after each call into the tool.</summary>
    public event Action? ToolUsed;
    /// <summary>A stroke, or an edit that can still be adjusted.</summary>
    public bool EditOpen => Stroking || Tool?.HasLiveEdit == true;
    public event Action<Exception>? ToolFailed;

    /// <summary>An error in a tool must not close the app and lose the open images.</summary>
    private void Use(Action<ITool> call)
    {
        if (Tool is not { } tool) return;
        try
        {
            call(tool);
        }
        catch (Exception e)
        {
            _stroke = MouseButton.None;
            try { tool.Cancel(); }
            catch (Exception) { /* The first error is the one to report. */ }
            ToolFailed?.Invoke(e);
        }
        ToolUsed?.Invoke();
        InvalidateVisual();
    }

    public ImageTab? Tab
    {
        get => _tab;
        set
        {
            if (_tab == value) return;
            if (_tab is not null)
            {
                _tab.Invalidated -= InvalidateVisual;
                _tab.Document.SelectionChanged -= SelectionMoved;
            }
            _tab = value;
            _tiles.Clear();
            if (_tab is null) return;
            _tab.Invalidated += InvalidateVisual;
            _tab.Document.SelectionChanged += SelectionMoved;
            _selectionEdges = null;
            _tab.Invalidate(_tab.Whole);
            Place();
        }
    }

    private Size ImageSize => new(_tab!.Document.Width, _tab.Document.Height);
    private Point Middle => new(Bounds.Width / 2, Bounds.Height / 2);

    public void Invalidate(RectI area) => _tab?.Invalidate(area);

    /// <summary>Composites the changed area and uploads the tiles it touches.</summary>
    public RectI Refresh()
    {
        if (_tab is null) return default;
        var area = _tab.Compose();
        if (area.IsEmpty) return area;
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
        return area;
    }

    private void Place()
    {
        if (_tab is null || _tab.Placed || Bounds.Width <= 0) return;
        _tab.Placed = true;
        Refit();
    }

    /// <summary>Space taken at the left and right edges by floating panels.</summary>
    public Func<(double Left, double Right)> Covered { get; set; } = () => default;

    private Viewport FittedView()
    {
        var (left, right) = Covered();
        // Narrow windows use the whole width; a tiny picture between panels would be worse.
        if (Bounds.Width - left - right < 320) (left, right) = (0, 0);
        var view = new Viewport();
        view.Fit(ImageSize, new Size(Bounds.Width - left - right, Bounds.Height));
        view.Offset += new Point(left, 0);
        return view;
    }

    private void FitNow()
    {
        var fitted = FittedView();
        (_tab!.View.Zoom, _tab.View.Offset) = (fitted.Zoom, fitted.Offset);
        _tab.Fitted = true;
    }

    /// <summary>Fits again if the user has not moved the view since the last fit.</summary>
    public void Refit()
    {
        if (_tab is not { Placed: true } || Bounds.Width <= 0) return;
        FitNow();
        Notify();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_tab is { Fitted: true }) Refit();
        else if (_tab is { Placed: true } && e.PreviousSize.Width > 0)
        {
            // What was in the middle stays in the middle.
            var grown = e.NewSize - e.PreviousSize;
            _tab.View.Offset += new Point(grown.Width / 2, grown.Height / 2);
            Changed();
        }
        Place();
    }

    /// <summary>Some of the image always stays on screen, so a view can't get lost.</summary>
    private void KeepInReach()
    {
        if (_tab is null || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        const double margin = 32;
        var view = _tab.View;
        var size = ImageSize * view.Zoom;
        double Limit(double offset, double image, double window)
        {
            var keep = Math.Min(Math.Min(margin, image), window);
            return Math.Clamp(offset, keep - image, window - keep);
        }
        view.Offset = new Point(
            Limit(view.Offset.X, size.Width, Bounds.Width), Limit(view.Offset.Y, size.Height, Bounds.Height));
    }

    /// <summary>The user moved the view.</summary>
    private void Changed()
    {
        if (_tab is not null) _tab.Fitted = false;
        Notify();
    }

    private void Notify()
    {
        KeepInReach();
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
        if (_beforeFit is { } before && view.Zoom == FittedView().Zoom)
        {
            view.Zoom = before.Zoom;
            view.Center(ImageSize, Bounds.Size);
            _beforeFit = null;
            Changed();
        }
        else
        {
            _beforeFit = (view.Zoom, view.Offset);
            FitNow();
            Notify();
        }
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
        // During a drag the move tools show their own box; the old selection border would trail behind.
        if (!(Stroking && ToolId.StartsWith("move-", StringComparison.Ordinal))) DrawSelection(context);
        if (Tool?.Overlay is { } overlay) DrawOverlay(context, overlay);
        if (_zoomStart is { } start)
            context.DrawRectangle(null, new Pen(Palette.Brush(this, "Accent"), 1), new Rect(start, _last).Normalize());
    }

    private List<Edge>? _selectionEdges;

    /// <summary>The selection border, traced again only after the selection changes.</summary>
    public IReadOnlyList<Edge> SelectionEdges =>
        _selectionEdges ??= _tab is null ? [] : Outline.Of(_tab.Document.Selection);

    private void SelectionMoved()
    {
        _selectionEdges = null;
        InvalidateVisual();
    }

    // A light line under a dark dashed one reads on any picture.
    private static readonly Pen Under = new(Brushes.White, 1);
    private static readonly Pen Over = new(Brushes.Black, 1, new DashStyle([4, 4], 0));

    private void DrawSelection(DrawingContext context)
    {
        var view = _tab!.View;
        foreach (var edge in SelectionEdges)
        {
            var from = view.ToView(new Point(edge.X1, edge.Y1));
            var to = view.ToView(new Point(edge.X2, edge.Y2));
            context.DrawLine(Under, from, to);
            context.DrawLine(Over, from, to);
        }
    }

    private void DrawOverlay(DrawingContext context, ToolOverlay overlay)
    {
        var view = _tab!.View;
        for (var i = 0; i < overlay.Outline.Count; i++)
        {
            var (x1, y1) = overlay.Outline[i];
            var (x2, y2) = overlay.Outline[(i + 1) % overlay.Outline.Count];
            var from = view.ToView(new Point(x1, y1));
            var to = view.ToView(new Point(x2, y2));
            context.DrawLine(Under, from, to);
            context.DrawLine(Over, from, to);
        }

        var edge = new Pen(Palette.Brush(this, "Accent"), 1.5);
        foreach (var handle in overlay.Handles)
        {
            var at = view.ToView(new Point(handle.X, handle.Y));
            if (handle.Kind == HandleKind.Scale)
                context.DrawRectangle(Brushes.White, edge, new Rect(at.X - 4, at.Y - 4, 8, 8));
            else
            {
                context.DrawEllipse(Brushes.White, edge, at, 5, 5);
                if (handle.Kind == HandleKind.RotationCenter) context.DrawEllipse(edge.Brush, null, at, 1.5, 1.5);
            }
        }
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

    /// <summary>A mouse reports half pressure, which would halve a pressure-sized brush.</summary>
    public static float Pressure(PointerType type, float reported) => type == PointerType.Pen ? reported : 1;

    private void UpdatePointer(Point mouse)
    {
        var overlay = ToolId.StartsWith("move-", StringComparison.Ordinal) ? Tool?.Overlay : null;
        var pointer = CanvasPointer.Default;
        if (overlay is { Outline.Count: 4 } && !SpaceHeld)
        {
            var view = _tab!.View;
            var pivot = overlay.Handles.First(h => h.Kind == HandleKind.RotationCenter);
            pointer = Pointers.At(mouse, [.. overlay.Outline.Select(p => view.ToView(new Point(p.X, p.Y)))],
                view.ToView(new Point(pivot.X, pivot.Y)));
        }
        if (pointer == Pointer) return;
        Pointer = pointer;
        Cursor = Pointers.Cursor(pointer);
    }

    private ToolInput Input(PointerEventArgs e, bool secondary, int clicks = 1)
    {
        var point = e.GetCurrentPoint(this);
        var image = _tab!.View.ToImage(point.Position);
        var keys = e.KeyModifiers;
        return new ToolInput(image.X, image.Y, secondary,
            keys.HasFlag(KeyModifiers.Control), keys.HasFlag(KeyModifiers.Shift), keys.HasFlag(KeyModifiers.Alt),
            Pressure(e.Pointer.Type, point.Properties.Pressure), clicks,
            point.Properties is { IsLeftButtonPressed: true, IsRightButtonPressed: true });
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        // A second button during a drag is reported to the tool as a move.
        if (_tab is not null && Stroking && _zoomStart is null)
        {
            var input = Input(e, _stroke == MouseButton.Right);
            Use(t => t.PointerMove(input));
            e.Handled = true;
        }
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
            var input = Input(e, button == MouseButton.Right, e.ClickCount);
            Use(t => t.PointerDown(input));
        }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_tab is null) return;
        var position = e.GetPosition(this);
        PointerAt?.Invoke(_tab.View.ToImage(position));
        if (!Stroking && !_panning) UpdatePointer(position);
        var delta = position - _last;
        _last = position;

        if (_panning) Scroll(delta.X, delta.Y);
        else if (_zoomStart is not null) InvalidateVisual();
        else if (Stroking)
        {
            var input = Input(e, _stroke == MouseButton.Right);
            Use(t => t.PointerMove(input));
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var button = e.GetCurrentPoint(this).Properties.PointerUpdateKind.GetMouseButton();
        if (_panning)
        {
            _panning = false;
            return;
        }
        if (_tab is null || !Stroking) return;
        if (button != _stroke)
        {
            var held = Input(e, _stroke == MouseButton.Right);
            if (_zoomStart is null) Use(t => t.PointerMove(held));
            return;
        }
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
        var last = Input(e, button == MouseButton.Right);
        Use(t => t.PointerUp(last));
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

    /// <summary>Commits whatever the tool still has open, a half drawn stroke included.</summary>
    public void FinishEdit()
    {
        _stroke = MouseButton.None;
        _zoomStart = null;
        Use(tool => tool.Finish());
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
        // Some drivers report an absurd first delta.
        var delta = new Vector(Math.Clamp(e.Delta.X, -5, 5), Math.Clamp(e.Delta.Y, -5, 5));
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            _tab.View.Step(e.GetPosition(this), e.Delta.Y > 0 ? 1 : -1);
            Changed();
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            Scroll((delta.Y + delta.X) * 60, 0);
        else
            Scroll(delta.X * 60, delta.Y * 60);
        e.Handled = true;
    }
}
