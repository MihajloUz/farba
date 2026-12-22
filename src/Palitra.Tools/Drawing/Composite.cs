using Palitra.Core;

namespace Palitra.Tools.Drawing;

internal static class Composite
{
    /// <summary>The visible layers of one area, as an area-sized surface.</summary>
    public static Func<RectI, Surface> Of(ToolContext context) => area =>
    {
        var surface = new Surface(area.Width, area.Height);
        Compositor.Render(context.Document, area, surface);
        return surface;
    };
}
