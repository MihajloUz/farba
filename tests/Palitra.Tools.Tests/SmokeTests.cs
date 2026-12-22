using Palitra.Core;
using Xunit;

namespace Palitra.Tools.Tests;

public class SmokeTests
{
    [Fact]
    public void Core_is_reachable() => Assert.Single(new Document(4, 3).Layers);
}
