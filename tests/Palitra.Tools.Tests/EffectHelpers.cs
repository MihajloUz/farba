using Palitra.Core;
using Palitra.Tools.Adjustments;
using Palitra.Tools.Effects;

namespace Palitra.Tools.Tests;

internal static class EffectHelpers
{
    public static IEffect Effect(string id) => EffectCatalog.All.Single(e => e.Id == id);

    /// <summary>Renders with the default settings, changed where given.</summary>
    public static Surface Render(
        string id, Surface source, RectI? area = null, params (string Id, double Value)[] settings) =>
        Render(id, source, default(Bgra), area, settings);

    public static Surface Render(
        string id, Surface source, Bgra color, RectI? area = null, params (string Id, double Value)[] settings)
    {
        var effect = Effect(id);
        var at = area ?? new RectI(0, 0, source.Width, source.Height);
        var values = (SliderValues)effect.Defaults;
        foreach (var (name, value) in settings) values = values.With(name, value);
        var result = new Surface(at.Width, at.Height);
        effect.Render(new EffectRender(source, at, result, color, CancellationToken.None), values);
        return result;
    }

    public static Surface Noise(int width, int height, bool opaque = true)
    {
        var random = new Random(1);
        var s = new Surface(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                s[x, y] = new Bgra((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256),
                    opaque ? (byte)255 : (byte)random.Next(256));
        return s;
    }
}
