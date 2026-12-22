using Palitra.Core;
using Xunit;

namespace Palitra.Core.Tests;

public class ToolContextTests
{
    [Fact]
    public void ColorsChanged_fires_only_when_a_color_changes()
    {
        var context = new ToolContext(new Document(1, 1));
        int calls = 0;
        context.ColorsChanged += () => calls++;

        context.Primary = new Bgra(1, 2, 3, 255);
        context.Primary = new Bgra(1, 2, 3, 255);
        context.Secondary = new Bgra(4, 5, 6, 255);

        Assert.Equal(2, calls);
    }

    [Fact]
    public void SettingsChanged_fires_only_when_a_setting_changes()
    {
        var context = new ToolContext(new Document(1, 1));
        int settings = 0, colors = 0;
        context.SettingsChanged += () => settings++;
        context.ColorsChanged += () => colors++;

        context.Tolerance = 10;
        context.Tolerance = 10;
        context.FloodMode = FloodMode.Global;

        Assert.Equal(2, settings);
        Assert.Equal(0, colors);
    }
}
