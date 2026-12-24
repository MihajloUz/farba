using Palitra.Core;

namespace Palitra.Tools.Adjustments;

public static class AdjustmentCatalog
{
    /// <summary>In menu order.</summary>
    public static IReadOnlyList<IAdjustment> All { get; } =
    [
        AutoLevel.Create(),
        BlackAndWhite.Create(),
        new SliderAdjustment("brightness-contrast", "Brightness and contrast",
            [
                new("brightness", "Brightness", -100, 100, 0, 1),
                new("contrast", "Contrast", -100, 100, 0, 1),
            ],
            (values, _) =>
            {
                // The usual contrast correction factor, on a scale of -255 to 255.
                double c = values["contrast"] * 2.55;
                double factor = 259 * (c + 255) / (255 * (259 - c));
                double add = values["brightness"] * 2.55;
                return ColorMath.Lookup(ColorMath.Table(v => factor * (v - 128) + 128 + add));
            }),
        Curves.Create(),
        Exposure.Create(),
        HighlightsShadows.Create(),
        HueSaturation.Create(),
        InvertAlpha.Create(),
        new SliderAdjustment("invert-colors", "Invert colors", [],
            (_, _) => ColorMath.Lookup(ColorMath.Table(v => 255 - v))),
        Levels.Create(),
        Posterize.Create(),
        Sepia.Create(),
        TemperatureTint.Create(),
    ];
}
