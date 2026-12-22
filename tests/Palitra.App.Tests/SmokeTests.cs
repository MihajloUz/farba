using Palitra.App;
using Xunit;

namespace Palitra.App.Tests;

public class SmokeTests
{
    [Fact]
    public void App_has_a_name() => Assert.False(string.IsNullOrWhiteSpace(AppInfo.Name));
}
