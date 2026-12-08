using Facturas.Web.Hosting;

namespace Facturas.Web.Tests.Arranque;

public sealed class BrowserLauncherTests
{
    [Fact]
    public void Opens_the_browser_only_when_the_flag_is_present()
    {
        Assert.True(BrowserLauncher.IsRequested(["--abrir-navegador"]));
        Assert.False(BrowserLauncher.IsRequested([]));
        Assert.False(BrowserLauncher.IsRequested(["--environment", "Production"]));
    }

    [Fact]
    public void Recognizes_the_flag_regardless_of_case()
    {
        Assert.True(BrowserLauncher.IsRequested(["--ABRIR-NAVEGADOR"]));
    }
}
