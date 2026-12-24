using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;

namespace Palitra.Tools.Tests;

internal static class AdjustmentHelpers
{
    public static IAdjustment Find(string id) => AdjustmentCatalog.All.Single(a => a.Id == id);

    public static Bgra Rgb(int r, int g, int b, int a = 255) => new((byte)b, (byte)g, (byte)r, (byte)a);

    public static Bgra Run(string id, AdjustmentParameters parameters, Bgra pixel)
    {
        var result = new Bgra[1];
        Find(id).Prepare(parameters, new Histogram())([pixel], result);
        return result[0];
    }

    public static Bgra Run(string id, Bgra pixel, params (string Id, double Value)[] settings)
    {
        var values = (SliderValues)Find(id).Defaults;
        foreach (var (name, value) in settings) values = values.With(name, value);
        return Run(id, values, pixel);
    }

    public static void AssertDefaultsChangeNothing(string id)
    {
        for (int v = 0; v < 256; v++)
        {
            var p = Rgb(v, 255 - v, v * 7 % 256, v);
            Assert.Equal(p, Run(id, Find(id).Defaults, p));
        }
    }
}
