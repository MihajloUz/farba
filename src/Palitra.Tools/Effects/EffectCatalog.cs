namespace Palitra.Tools.Effects;

public static class EffectCatalog
{
    /// <summary>In menu order.</summary>
    public static IReadOnlyList<IEffect> All { get; } =
    [
        new GaussianBlur(),
        new MotionBlur(),
        PathBlur.Radial(),
        PathBlur.Zoom(),
        new AddNoise(),
        new Median(),
        new ReduceNoise(),
        new Glow(),
        new Sharpen(),
        new Vignette(),
        new Pixelate(),
        new DropShadow(),
        new EdgeDetect(),
        new Emboss(),
        new Outline(),
    ];
}
