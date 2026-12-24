using Palitra.Core;

namespace Palitra.Tools.Adjustments;

public sealed record LevelsChannel(
    byte InputBlack, byte InputWhite, double Gamma, byte OutputBlack, byte OutputWhite);

/// <summary>Each color's own levels apply first, then the common <see cref="Rgb"/> ones.</summary>
public sealed record LevelsSettings(
    LevelsChannel Rgb, LevelsChannel Red, LevelsChannel Green, LevelsChannel Blue) : AdjustmentParameters;

internal static class Levels
{
    private static readonly LevelsChannel Unchanged = new(0, 255, 1, 0, 255);

    public static IAdjustment Create() => new TypedAdjustment<LevelsSettings>("levels", "Levels",
        new LevelsSettings(Unchanged, Unchanged, Unchanged, Unchanged),
        settings =>
        {
            var common = Table(settings.Rgb);
            byte[] Both(LevelsChannel channel)
            {
                var first = Table(channel);
                return ColorMath.Table(v => common[first[v]]);
            }
            return ColorMath.Lookup(Both(settings.Red), Both(settings.Green), Both(settings.Blue));
        });

    /// <summary>
    /// White is kept at least one step above black, and gamma between 0.1 and 10. Output
    /// points may be reversed, which inverts.
    /// </summary>
    private static byte[] Table(LevelsChannel c)
    {
        int black = Math.Min((int)c.InputBlack, 254);
        int white = Math.Max((int)c.InputWhite, black + 1);
        double gamma = double.IsNaN(c.Gamma) ? 1 : Math.Clamp(c.Gamma, 0.1, 10);
        return ColorMath.Table(v =>
        {
            double t = Math.Clamp((v - black) / (double)(white - black), 0, 1);
            return c.OutputBlack + Math.Pow(t, 1 / gamma) * (c.OutputWhite - c.OutputBlack);
        });
    }
}
