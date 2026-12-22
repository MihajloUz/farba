using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>How painting with a color changes one pixel, shared by pencil, brush and fill.</summary>
internal static class ColorPaint
{
    public static Func<Bgra, float, Bgra> For(ToolContext context, bool secondary)
    {
        var color = secondary ? context.Secondary : context.Primary;
        return context.Overwrite
            ? (under, strength) => PixelMath.Mix(under, color, strength)
            : (under, strength) => PixelMath.Over(under, color, strength);
    }
}
