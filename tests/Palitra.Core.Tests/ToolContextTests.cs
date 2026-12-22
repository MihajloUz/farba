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
}
