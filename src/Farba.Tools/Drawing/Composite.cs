using Farba.Core;

namespace Farba.Tools.Drawing;

internal static class Composite
{
    /// <summary>The visible layers of one area, as an area-sized surface.</summary>
    public static Surface Area(Document document, RectI area)
    {
        var surface = new Surface(area.Width, area.Height);
        Compositor.Render(document, area, surface);
        return surface;
    }
}
