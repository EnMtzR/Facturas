using System.Net;
using System.Text.RegularExpressions;
using Facturas.Domain.Clientes;
using Facturas.Web.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Clientes;

public class ClienteWebTests
{
    private static Dictionary<string, string> ValidForm() => new()
    {
        ["Rfc"] = "XAXX010101000",
        ["LegalName"] = "Comercializadora del Valle, S.A. de C.V.",
        ["PostalCode"] = "64000",
        ["RegimenFiscal"] = "601",
        ["UsoCfdi"] = "G03",
        ["Email"] = "cliente@example.com",
    };

    [Fact]
    public async Task Cliente_form_shows_every_field_and_catalog()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Clientes/Create"));

        Assert.Contains("name=\"Rfc\"", html);
        Assert.Contains("name=\"LegalName\"", html);
        Assert.Contains("name=\"PostalCode\"", html);
        Assert.Contains("name=\"RegimenFiscal\"", html);
        Assert.Contains("name=\"UsoCfdi\"", html);
        Assert.Contains("name=\"Email\"", html);
        Assert.Contains("General de Ley Personas Morales", html);
        Assert.Contains("Gastos en general", html);
    }

    [Fact]
    public async Task Creating_a_cliente_saves_it_and_lists_it()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var form = await FormWithTokenAsync(client, "/Clientes/Create");

        var post = await client.PostAsync("/Clientes/Create", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var list = await HtmlTest.ReadHtmlAsync(await client.GetAsync(post.Headers.Location));
        Assert.Contains("El Cliente se guardó.", list);
        Assert.Contains("Comercializadora del Valle, S.A. de C.V.", list);
        Assert.Contains("cliente@example.com", list);
    }

    [Fact]
    public async Task Editing_a_cliente_updates_every_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var createForm = await FormWithTokenAsync(client, "/Clientes/Create");
        var created = await client.PostAsync("/Clientes/Create", new FormUrlEncodedContent(createForm));
        var listHtml = await client.GetStringAsync(created.Headers.Location);
        var editPath = Regex.Match(listHtml, "/Clientes/Edit/(\\d+)").Value;

        var form = await FormWithTokenAsync(client, editPath);
        form["LegalName"] = "Comercializadora del Valle Norte";
        form["Email"] = "";
        var post = await client.PostAsync(editPath, new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var list = await HtmlTest.ReadHtmlAsync(await client.GetAsync(post.Headers.Location));
        Assert.Contains("Comercializadora del Valle Norte", list);
        Assert.Contains("Los datos del Cliente se actualizaron.", list);
    }

    [Fact]
    public async Task Invalid_email_is_rejected_with_a_spanish_message()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var form = await FormWithTokenAsync(client, "/Clientes/Create");
        form["Email"] = "no-es-un-correo";

        var response = await client.PostAsync("/Clientes/Create", new FormUrlEncodedContent(form));
        var html = await HtmlTest.ReadHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("El correo no tiene un formato válido.", html);
    }

    [Fact]
    public async Task Cliente_survives_a_full_application_restart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-clientes-{Guid.NewGuid():N}.db");

        await using (var firstRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
        {
            using var client = firstRun.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var form = await FormWithTokenAsync(client, "/Clientes/Create");
            var post = await client.PostAsync("/Clientes/Create", new FormUrlEncodedContent(form));
            Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: true))
        {
            using var client = secondRun.CreateClient();
            var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Clientes"));

            Assert.Contains("Comercializadora del Valle, S.A. de C.V.", html);
        }
    }

    private static async Task<Dictionary<string, string>> FormWithTokenAsync(HttpClient client, string path)
    {
        var form = ValidForm();
        form["__RequestVerificationToken"] = await HtmlTest.TokenAsync(client, path);
        return form;
    }
}
