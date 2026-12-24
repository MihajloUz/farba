using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

public class AutoLevelTests
{
    [Fact]
    public void Auto_level_stretches_each_channel_to_the_full_range()
    {
        var d = new Document(4, 1);
        var row = d.Layers[0].Surface.Row(0);
        row[0] = Rgb(50, 10, 77);
        row[1] = Rgb(100, 20, 77);
        row[2] = Rgb(150, 30, 77);
        row[3] = Rgb(255, 255, 255, 0); // invisible, so it does not count

        new AdjustmentSession(d, Find("auto-level")).Finish();

        var s = d.Layers[0].Surface;
        Assert.Equal(Rgb(0, 0, 77), s[0, 0]);
        Assert.Equal(Rgb(128, 128, 77), s[1, 0]);
        Assert.Equal(Rgb(255, 255, 77), s[2, 0]);
    }
}
