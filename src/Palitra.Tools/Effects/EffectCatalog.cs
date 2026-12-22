namespace Palitra.Tools.Effects;

public static class EffectCatalog
{
    /// <summary>In menu order.</summary>
    public static IReadOnlyList<IEffect> All { get; } =
    [
        new GaussianBlur(),
        new MotionBlur(),
        new Sharpen(),
    ];
}
