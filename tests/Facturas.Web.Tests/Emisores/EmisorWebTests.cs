using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Facturas.Web.Tests.Emisores;

public class EmisorWebTests
{
    private static Dictionary<string, string> ValidForm() => new()
    {
        ["Rfc"] = "ABC120101AB1",
        ["LegalName"] = "Distribuidora del Norte, S.A. de C.V.",
        ["RegimenFiscal"] = "601",
        ["ExpeditionPostalCode"] = "64000",
        ["Serie"] = "F",
    };

    [Fact]
    public async Task Form_shows_every_emisor_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/Emisor");
        var html = await ReadHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Datos del Emisor", html);
        Assert.Contains("name=\"Rfc\"", html);
        Assert.Contains("name=\"LegalName\"", html);
        Assert.Contains("name=\"RegimenFiscal\"", html);
        Assert.Contains("name=\"ExpeditionPostalCode\"", html);
        Assert.Contains("name=\"Serie\"", html);
    }

    [Fact]
    public async Task Invalid_rfc_is_rejected_with_a_spanish_message_that_names_the_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var form = await FormWithTokenAsync(client);
        form["Rfc"] = "ABC991332AB1";

        var response = await client.PostAsync("/Emisor", new FormUrlEncodedContent(form));
        var html = await ReadHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("El RFC no tiene un formato válido.", html);
    }

    [Fact]
    public async Task Empty_required_field_is_rejected_with_a_spanish_message_that_names_the_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var form = await FormWithTokenAsync(client);
        form["LegalName"] = "";

        var response = await client.PostAsync("/Emisor", new FormUrlEncodedContent(form));
        var html = await ReadHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("La razón social es obligatoria.", html);
    }

    [Fact]
    public async Task Valid_emisor_is_saved_and_shown_again_after_redirect()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var form = await FormWithTokenAsync(client);

        var post = await client.PostAsync("/Emisor", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var redirected = WebUtility.HtmlDecode(await client.GetStringAsync(post.Headers.Location));
        Assert.Contains("Los datos del Emisor se guardaron.", redirected);
        Assert.Contains("Distribuidora del Norte, S.A. de C.V.", redirected);
        Assert.Contains("64000", redirected);

        var home = WebUtility.HtmlDecode(await client.GetStringAsync("/"));
        Assert.Contains("Emisor configurado", home);
        Assert.DoesNotContain("Todavía no has configurado", home);
    }

    [Fact]
    public async Task Emisor_survives_a_full_application_restart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-web-restart-{Guid.NewGuid():N}.db");

        await using (var firstRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
        {
            using var client = firstRun.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var form = await FormWithTokenAsync(client);
            var post = await client.PostAsync("/Emisor", new FormUrlEncodedContent(form));
            Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        }

        SqliteConnection.ClearAllPools();

        await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: true))
        {
            using var client = secondRun.CreateClient();
            var html = WebUtility.HtmlDecode(await client.GetStringAsync("/Emisor"));

            Assert.Contains("Distribuidora del Norte, S.A. de C.V.", html);
            Assert.Contains("64000", html);
        }
    }

    private static async Task<string> ReadHtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static async Task<Dictionary<string, string>> FormWithTokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/Emisor");
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "El formulario debe incluir el token antiforgery.");

        var form = ValidForm();
        form["__RequestVerificationToken"] = match.Groups[1].Value;
        return form;
    }
}
