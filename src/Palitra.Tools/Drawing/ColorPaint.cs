using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>How painting with a color changes one pixel, shared by pencil, brush and fill.</summary>
internal static class ColorPaint
{
    public static Func<Bgra, float, Bgra> For(ToolContext context, bool secondary)
    {
        var color = secondary ? context.Secondary : context.Primary;
        if (context.Overwrite) return (under, strength) => PixelMath.Mix(under, color, strength);
        var mode = context.BlendMode;
        return (under, strength) =>
            Blending.Blend(under, color, mode, PixelMath.Round(strength * 255));
    }
}
