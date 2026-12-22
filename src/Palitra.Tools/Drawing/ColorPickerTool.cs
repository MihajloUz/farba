using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Sets the primary (left button) or secondary (right button) color from the canvas.
/// Ctrl reads the whole image instead of the active layer.
/// </summary>
public sealed class ColorPickerTool(ToolContext context) : ITool
{
    private bool _picking, _secondary;

    public string Id => "color-picker";

    public void PointerDown(ToolInput input)
    {
        _picking = true;
        _secondary = input.Secondary;
        Pick(input);
    }

    public void PointerMove(ToolInput input)
    {
        if (_picking) Pick(input);
    }

    public void PointerUp(ToolInput input) => _picking = false;

    public void Cancel() => _picking = false;

    private void Pick(ToolInput input)
    {
        var document = context.Document;
        int x = (int)Math.Floor(input.X), y = (int)Math.Floor(input.Y);
        if (x < 0 || y < 0 || x >= document.Width || y >= document.Height) return;

        int size = Math.Max(1, context.PickerSampleSize);
        var area = new RectI(x - size / 2, y - size / 2, size, size)
            .Intersect(new RectI(0, 0, document.Width, document.Height));
        var color = input.Ctrl || context.SampleSource == SampleSource.Image
            ? Average(Composite.Area(document, area), new RectI(0, 0, area.Width, area.Height))
            : Average(document.Layers[document.ActiveLayerIndex].Surface, area);
        if (_secondary) context.Secondary = color;
        else context.Primary = color;
    }

    /// <summary>Colors count by their alpha, so transparent pixels do not darken the result.</summary>
    private static Bgra Average(Surface surface, RectI area)
    {
        long b = 0, g = 0, r = 0, a = 0;
        for (int y = area.Y; y < area.Y + area.Height; y++)
            foreach (var p in surface.Row(y).Slice(area.X, area.Width))
            {
                b += p.B * p.A;
                g += p.G * p.A;
                r += p.R * p.A;
                a += p.A;
            }
        long count = (long)area.Width * area.Height;
        if (count == 1) return surface[area.X, area.Y];
        if (a == 0) return default;
        return new Bgra(
            (byte)((b + a / 2) / a), (byte)((g + a / 2) / a), (byte)((r + a / 2) / a),
            (byte)((a + count / 2) / count));
    }
}
