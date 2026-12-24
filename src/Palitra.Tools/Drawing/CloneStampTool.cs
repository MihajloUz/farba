using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Paints with pixels taken from elsewhere. Ctrl+click sets the source; the distance from it
/// to the first stroke then stays until a new source is set. The alpha of the button's color
/// sets the opacity.
/// </summary>
public sealed class CloneStampTool(ToolContext context) : StrokeTool(context), ITool
{
    /// <summary>
    /// The picture and layer are held weakly: the tool lives as long as the window, and a source
    /// must not keep a closed picture in memory. A picture that is gone means no source.
    /// </summary>
    private sealed class Source(Document document, Layer layer, double x, double y)
    {
        public WeakReference<Document> Document { get; } = new(document);
        public WeakReference<Layer> Layer { get; } = new(layer);
        public double X => x;
        public double Y => y;

        /// <summary>From a painted pixel to the one it reads, once a stroke has fixed it.</summary>
        public (int X, int Y)? Offset { get; set; }
    }

    private Source? _source;
    private (double X, double Y)? _painting;

    public override string Id => "clone-stamp";
    private protected override string EntryName => "Clone stamp";
    private protected override bool CanSmooth => true;

    /// <summary>A marker on the point being read.</summary>
    public ToolOverlay? Overlay
    {
        get
        {
            if (Current is not { } source) return null;
            double x = source.X, y = source.Y;
            if (_painting is { } at && source.Offset is { } offset)
                (x, y) = (at.X + offset.X, at.Y + offset.Y);
            return new ToolOverlay([], [new ToolHandle(x, y, HandleKind.CloneSource)]);
        }
    }

    /// <summary>The source, unless it was set in another document.</summary>
    private Source? Current =>
        _source is { } source && source.Document.TryGetTarget(out var document)
            && ReferenceEquals(document, Context.Document) ? source : null;

    private protected override bool Starts(ToolInput press)
    {
        var document = Context.Document;
        if (press.Ctrl)
        {
            _source = new Source(document, document.Layers[document.ActiveLayerIndex], press.X, press.Y);
            return false;
        }
        return Current is not null;
    }

    private protected override PixelPaint Paint(ToolInput press, StrokeBuffer buffer)
    {
        var source = Current!;
        var offset = source.Offset ??= (
            (int)Math.Floor(source.X) - (int)Math.Floor(press.X),
            (int)Math.Floor(source.Y) - (int)Math.Floor(press.Y));

        var document = Context.Document;
        var active = document.Layers[document.ActiveLayerIndex];
        // A source layer that has since been removed gives way to the active one.
        var layer = source.Layer.TryGetTarget(out var from) && document.Layers.Contains(from) ? from : active;
        var pixels = layer.Surface;
        // Reading the painted layer takes it as it was, or the copy would copy itself.
        bool own = ReferenceEquals(layer, active);

        float opacity = (press.Secondary ? Context.Secondary : Context.Primary).A / 255f;
        bool overwrite = Context.Overwrite;
        var mode = Context.BlendMode;
        return (x, y, under, strength) =>
        {
            int fromX = x + offset.X, fromY = y + offset.Y;
            if ((uint)fromX >= (uint)pixels.Width || (uint)fromY >= (uint)pixels.Height) return under;
            var color = own ? buffer.Original(fromX, fromY) : pixels[fromX, fromY];
            return overwrite
                ? PixelMath.Mix(under, color, strength * opacity)
                : Blending.Blend(under, color, mode, PixelMath.Round(strength * opacity * 255));
        };
    }

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, StrokePoint from, StrokePoint to)
    {
        _painting = (to.X, to.Y);
        Tip.Stroke(edit, buffer, Context, from, to);
    }

    private protected override void Ended() => _painting = null;
}
