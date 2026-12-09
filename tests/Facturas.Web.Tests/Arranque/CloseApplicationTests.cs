using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Facturas.Web.Tests.Arranque;

public sealed class CloseApplicationTests
{
    [Fact]
    public async Task The_interface_offers_a_button_to_close_the_application()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await client.GetStringAsync("/");

        Assert.Contains("Cerrar aplicación", html);
    }

    [Fact]
    public async Task Closing_from_the_page_responds_and_then_stops_the_application()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var lifetime = factory.Services.GetRequiredService<IHostApplicationLifetime>();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStopping.Register(() => stopped.TrySetResult());
        var token = await HtmlTest.TokenAsync(client, "/");

        var response = await client.PostAsync(
            "/Home/Close",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(response);
        Assert.Contains("Facturas se cerró", html);
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
