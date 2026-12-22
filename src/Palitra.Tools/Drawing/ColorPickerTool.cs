using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Sets the primary (left button) or secondary (right button) color from the canvas.
/// Ctrl reads the whole image instead of the active layer.
/// </summary>
public sealed class ColorPickerTool(ToolContext context, Func<RectI, Surface>? composite = null) : ITool
{
    private readonly Func<RectI, Surface> _composite = composite ?? Composite.Of(context);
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

        var color = input.Ctrl || context.SampleSource == SampleSource.Image
            ? _composite(new RectI(x, y, 1, 1))[0, 0]
            : document.Layers[document.ActiveLayerIndex].Surface[x, y];
        if (_secondary) context.Secondary = color;
        else context.Primary = color;
    }
}
