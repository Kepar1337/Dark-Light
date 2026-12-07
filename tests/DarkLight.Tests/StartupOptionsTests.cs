using DarkLight.Core;

namespace DarkLight.Tests;

public class StartupOptionsTests
{
    [Fact]
    public void Parse_ReadsBothSwitches()
    {
        Assert.Equal(new StartupOptions(Minimized: true, Updated: true), StartupOptions.Parse(["--minimized", "--UPDATED"]));
    }

    [Fact]
    public void Parse_WithoutSwitches_IsInteractiveStart()
    {
        Assert.Equal(new StartupOptions(Minimized: false, Updated: false), StartupOptions.Parse([]));
    }
}
