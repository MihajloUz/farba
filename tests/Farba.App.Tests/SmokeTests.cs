using Farba.App;
using Xunit;

namespace Farba.App.Tests;

public class SmokeTests
{
    [Fact]
    public void App_has_a_name() => Assert.False(string.IsNullOrWhiteSpace(AppInfo.Name));
}
