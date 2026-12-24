using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class BlackAndWhite
{
    /// <summary>Grays by perceived brightness.</summary>
    public static IAdjustment Create() => new SliderAdjustment("black-and-white", "Black and white",
        [],
        (_, _) => ColorMath.PerPixel(p =>
        {
            byte gray = ColorMath.Luma(p);
            return new Bgra(gray, gray, gray, p.A);
        }));
}
