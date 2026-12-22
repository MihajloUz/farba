using Palitra.Core;
using Palitra.Tools.Drawing;
using Palitra.Tools.Handles;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>
/// Draws a preset shape. After the drag it stays live: it can be moved, resized and turned,
/// and follows the tool settings, until <see cref="Finish"/>.
/// </summary>
public sealed class ShapeTool(ToolContext context) : ITool
{
    private sealed class Shape
    {
        public required Document Document;
        public required bool Secondary;
        public RectI Box;
        public BoxTransform Transform;
        public (double X, double Y)? Pivot;
        public LiveRaster? Raster;

        public (double X, double Y) Center => Pivot ?? (Transform.CenterX, Transform.CenterY);
    }

    /// <summary>A drag on the shape; <see cref="Gesture"/> is null while the shape is first drawn.</summary>
    private sealed record Drag(
        BoxGesture? Gesture, double X, double Y, BoxTransform From, (double X, double Y)? Pivot,
        int SideX, int SideY, bool Secondary);

    private Shape? _shape;
    private Drag? _drag;

    public string Id => "shapes";

    /// <summary>
    /// The outline of a shape as SVG path data in a 24 by 24 square: the same geometry the
    /// tool draws, for its picture in a list.
    /// </summary>
    public static string IconPath(ShapeKind kind)
    {
        // Boxes are drawn wider than tall, so that they do not read as squares and circles.
        float height = kind is ShapeKind.Rectangle or ShapeKind.RoundedRectangle or ShapeKind.Ellipse ? 14 : 18;
        using var path = ShapeGeometry.Build(kind, 18, height, 4);
        path.Offset(12, 12);
        return path.ToSvgPathData();
    }
    public bool HasLiveEdit => _shape?.Raster is not null;
    public double? Angle => _shape is { Raster: not null } s ? s.Transform.Angle * 180 / Math.PI : null;

    public ToolOverlay? Overlay => _shape is { Raster: not null } s
        ? BoxHandles.Overlay(s.Box, s.Transform, s.Center)
        : null;

    public void PointerDown(ToolInput input)
    {
        if (_drag is not null) return;
        double screen = context.ImagePixelsPerScreenPixel;
        if (_shape is { } s && !BoxHandles.IsFar(s.Box, s.Transform, input.X, input.Y, screen))
        {
            var (gesture, sideX, sideY) = BoxHandles.HitTest(
                s.Box, s.Transform, s.Center, input, screen);
            _drag = new Drag(gesture, input.X, input.Y, s.Transform, s.Pivot, sideX, sideY, input.Secondary);
            return;
        }

        Finish();
        _shape = new Shape { Document = context.Document, Secondary = input.Secondary };
        _drag = new Drag(null, Math.Round(input.X), Math.Round(input.Y), default, null, 0, 0, input.Secondary);
    }

    public void PointerMove(ToolInput input)
    {
        if (_drag is not { } drag || _shape is not { } s) return;
        double dx = input.X - drag.X, dy = input.Y - drag.Y;
        switch (drag.Gesture)
        {
            case null:
                Stretch(s, drag, input);
                return;
            case BoxGesture.Pivot:
                var start = drag.Pivot ?? (drag.From.CenterX, drag.From.CenterY);
                s.Pivot = (start.X + dx, start.Y + dy);
                return;
            case BoxGesture.Move:
                (dx, dy) = (Math.Round(dx), Math.Round(dy));
                if (drag.Pivot is { } p) s.Pivot = (p.X + dx, p.Y + dy);
                Change(s, drag.From with { CenterX = drag.From.CenterX + dx, CenterY = drag.From.CenterY + dy });
                return;
            case BoxGesture.Scale:
                Change(s, BoxHandles.Scaled(s.Box, drag.From, drag.SideX, drag.SideY, input));
                return;
            case BoxGesture.Rotate:
                Change(s, BoxHandles.Rotated(drag.From, drag.Pivot, drag.X, drag.Y, input));
                return;
        }
    }

    public void PointerUp(ToolInput input)
    {
        if (_drag is null) return;
        PointerMove(input);
        _drag = null;
        if (_shape is { Raster: null }) _shape = null; // a click, not a shape
    }

    public bool Nudge(int dx, int dy)
    {
        if (_shape is not { Raster: not null } s) return false;
        // With the right button held, the arrows turn the shape by whole degrees.
        if (_drag is { Secondary: true })
        {
            double angle = s.Transform.Angle + (dx + dy) * Math.PI / 180;
            Change(s, s.Transform with { Angle = angle });
        }
        else
        {
            if (s.Pivot is { } p) s.Pivot = (p.X + dx, p.Y + dy);
            Change(s, s.Transform with { CenterX = s.Transform.CenterX + dx, CenterY = s.Transform.CenterY + dy });
        }
        return true;
    }

    public void Finish()
    {
        _shape?.Raster?.Commit();
        End();
    }

    public void Cancel() => End();

    private void End()
    {
        if (_shape?.Raster is { } raster)
        {
            context.SettingsChanged -= Redraw;
            context.ColorsChanged -= Redraw;
            raster.Dispose();
        }
        _shape = null;
        _drag = null;
    }

    /// <summary>Sizes the new shape from the press to the pointer.</summary>
    private void Stretch(Shape s, Drag drag, ToolInput input)
    {
        double dx = Math.Round(input.X) - drag.X, dy = Math.Round(input.Y) - drag.Y;
        if (input.Shift)
        {
            double side = Math.Max(Math.Abs(dx), Math.Abs(dy));
            (dx, dy) = (Math.CopySign(side, dx), Math.CopySign(side, dy));
        }
        // With Alt the press is the middle of the shape.
        double left = input.Alt ? drag.X - Math.Abs(dx) : Math.Min(drag.X, drag.X + dx);
        double top = input.Alt ? drag.Y - Math.Abs(dy) : Math.Min(drag.Y, drag.Y + dy);
        double width = Math.Abs(dx) * (input.Alt ? 2 : 1), height = Math.Abs(dy) * (input.Alt ? 2 : 1);
        if (width < 1 || height < 1) return;

        s.Box = new RectI((int)left, (int)top, (int)width, (int)height);
        s.Transform = new BoxTransform(left + width / 2, top + height / 2, 1, 1, 0);
        if (s.Raster is null)
        {
            s.Raster = new LiveRaster(s.Document, "Shape");
            context.SettingsChanged += Redraw;
            context.ColorsChanged += Redraw;
        }
        Redraw();
    }

    private void Change(Shape s, BoxTransform transform)
    {
        if (transform == s.Transform) return;
        s.Transform = transform;
        Redraw();
    }

    private void Redraw()
    {
        if (_shape is not { Raster: { } raster } s) return;
        var t = s.Transform;
        using var path = ShapeGeometry.Build(
            context.ShapeKind,
            (float)Math.Abs(s.Box.Width * t.ScaleX), (float)Math.Abs(s.Box.Height * t.ScaleY),
            (float)context.CornerRadius);
        // Mirroring and turning move the outline; its width stays as chosen.
        var place = SKMatrix.CreateTranslation((float)t.CenterX, (float)t.CenterY)
            .PreConcat(SKMatrix.CreateRotation((float)t.Angle))
            .PreConcat(SKMatrix.CreateScale(Math.Sign(t.ScaleX), Math.Sign(t.ScaleY)));
        path.Transform(place);

        var style = context.ShapeStyle;
        using var fill = Pens.Fill(context);
        using var stroke = Pens.Stroke(context);
        var layers = new List<RasterLayer>(2);
        if (style != ShapeStyle.Outline)
        {
            bool other = style == ShapeStyle.Both;
            layers.Add(Layer(path, fill, s.Secondary ^ other));
        }
        if (style != ShapeStyle.Filled)
            layers.Add(Layer(path, stroke, s.Secondary));
        raster.Draw([.. layers]);
    }

    private RasterLayer Layer(SKPath path, SKPaint pen, bool secondary)
    {
        var bounds = path.Bounds;
        // Corners of an outline can reach past the path by more than half its width.
        float reach = pen.StrokeWidth * pen.StrokeMiter;
        bounds.Inflate(reach, reach);
        return new RasterLayer(
            bounds, canvas => canvas.DrawPath(path, pen),
            ColorPaint.For(context, secondary), ColorPaint.Solid(context, secondary));
    }
}
