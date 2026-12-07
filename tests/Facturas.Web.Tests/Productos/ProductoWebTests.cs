using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Facturas.Web.Tests.Productos;

public class ProductoWebTests
{
    private static Dictionary<string, string> ValidForm() => new()
    {
        ["Sku"] = "ANT2",
        ["ProductSatKey"] = "43221703",
        ["UnitKey"] = "H87",
        ["Description"] = "Antena para TV de PVC modelo T 3 mts",
        ["Unit"] = "Pieza",
    };

    [Fact]
    public async Task Producto_form_shows_every_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Productos/Create"));

        Assert.Contains("name=\"Sku\"", html);
        Assert.Contains("name=\"ProductSatKey\"", html);
        Assert.Contains("name=\"UnitKey\"", html);
        Assert.Contains("name=\"Description\"", html);
        Assert.Contains("name=\"Unit\"", html);
    }

    [Fact]
    public async Task Creating_a_producto_saves_it_with_a_normalized_sku()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var form = await FormWithTokenAsync(client, "/Productos/Create");
        form["Sku"] = "  ant   2  ";

        var post = await client.PostAsync("/Productos/Create", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var list = await HtmlTest.ReadHtmlAsync(await client.GetAsync(post.Headers.Location));
        Assert.Contains("El Producto se guardó.", list);
        Assert.Contains("ANT 2", list);
        Assert.Contains("43221703", list);
        Assert.Contains("H87", list);
        Assert.Contains("Antena para TV de PVC modelo T 3 mts", list);
        Assert.Contains("Pieza", list);
    }

    [Fact]
    public async Task Creating_a_second_producto_with_the_same_sku_is_rejected_with_a_spanish_message()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var first = await FormWithTokenAsync(client, "/Productos/Create");
        var created = await client.PostAsync("/Productos/Create", new FormUrlEncodedContent(first));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var duplicateForm = await FormWithTokenAsync(client, "/Productos/Create");
        duplicateForm["Sku"] = "  ant2  ";
        duplicateForm["Description"] = "Otra antena";
        var duplicate = await client.PostAsync("/Productos/Create", new FormUrlEncodedContent(duplicateForm));

        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(duplicate);
        Assert.Contains("Ya existe un Producto con el SKU ANT2.", html);
    }

    [Fact]
    public async Task Editing_a_producto_to_an_existing_sku_is_rejected_with_a_spanish_message()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var first = await FormWithTokenAsync(client, "/Productos/Create");
        await client.PostAsync("/Productos/Create", new FormUrlEncodedContent(first));

        var second = await FormWithTokenAsync(client, "/Productos/Create");
        second["Sku"] = "BATERIA";
        second["Description"] = "Batería recargable";
        await client.PostAsync("/Productos/Create", new FormUrlEncodedContent(second));

        var listHtml = await client.GetStringAsync("/Productos");
        var editPaths = Regex.Matches(listHtml, "/Productos/Edit/(\\d+)");
        Assert.Equal(2, editPaths.Count);
        var editPath = editPaths[1].Value;

        var form = await FormWithTokenAsync(client, editPath);
        form["Sku"] = "  ant2  ";
        var post = await client.PostAsync(editPath, new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(post);
        Assert.Contains("Ya existe un Producto con el SKU ANT2.", html);

        var list = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Productos"));
        Assert.Contains("BATERIA", list);
    }

    [Fact]
    public async Task Editing_a_producto_updates_every_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var createForm = await FormWithTokenAsync(client, "/Productos/Create");
        var created = await client.PostAsync("/Productos/Create", new FormUrlEncodedContent(createForm));
        var listHtml = await client.GetStringAsync(created.Headers.Location);
        var editPath = Regex.Match(listHtml, "/Productos/Edit/(\\d+)").Value;

        var form = await FormWithTokenAsync(client, editPath);
        form["ProductSatKey"] = "43221704";
        form["UnitKey"] = "E48";
        form["Description"] = "Antena para TV modelo T 3 mts";
        form["Unit"] = "Servicio";
        var post = await client.PostAsync(editPath, new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var list = await HtmlTest.ReadHtmlAsync(await client.GetAsync(post.Headers.Location));
        Assert.Contains("Los datos del Producto se actualizaron.", list);
        Assert.Contains("43221704", list);
        Assert.Contains("E48", list);
        Assert.Contains("Antena para TV modelo T 3 mts", list);
        Assert.Contains("Servicio", list);
    }

    [Fact]
    public async Task Marking_a_producto_in_blacklist_shows_it_in_the_blacklist_view()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var producto = await TestSeed.ProductoAsync(factory, "ANT2", "Antena para TV");
        await TestSeed.ProductoAsync(factory, "BATERIA", "Batería recargable");

        var post = await SetBlacklistAsync(client, producto.Id, isBlacklisted: true, returnUrl: "/Productos/Blacklist");

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal("/Productos/Blacklist", post.Headers.Location!.ToString());
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Productos/Blacklist"));
        Assert.Contains("El Producto se marcó en lista negra.", html);
        Assert.Contains("ANT2", html);
        Assert.DoesNotContain("BATERIA", html);
    }

    [Fact]
    public async Task Removing_a_producto_from_blacklist_hides_it_from_the_blacklist_view()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var producto = await TestSeed.ProductoAsync(factory, "ANT2", "Antena para TV");

        var marked = await SetBlacklistAsync(client, producto.Id, isBlacklisted: true, returnUrl: "/Productos/Blacklist");
        Assert.Equal(HttpStatusCode.Redirect, marked.StatusCode);

        var unmarked = await SetBlacklistAsync(client, producto.Id, isBlacklisted: false, returnUrl: "/Productos/Blacklist");
        Assert.Equal(HttpStatusCode.Redirect, unmarked.StatusCode);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Productos/Blacklist"));
        Assert.Contains("El Producto se quitó de la lista negra.", html);
        Assert.Contains("No hay Productos en lista negra.", html);
        Assert.DoesNotContain("ANT2", html);
    }

    [Fact]
    public async Task Marking_a_producto_in_blacklist_from_its_edit_screen_confirms_and_stays_there()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var producto = await TestSeed.ProductoAsync(factory, "ANT2", "Antena para TV");
        var editPath = $"/Productos/Edit/{producto.Id}";

        var post = await SetBlacklistAsync(client, producto.Id, isBlacklisted: true, returnUrl: editPath);

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(editPath, post.Headers.Location!.ToString());
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync(editPath));
        Assert.Contains("El Producto se marcó en lista negra.", html);
        Assert.Contains("En lista negra", html);
        Assert.Contains("Quitar de lista negra", html);
    }

    private static async Task<Dictionary<string, string>> FormWithTokenAsync(HttpClient client, string path)
    {
        var form = ValidForm();
        form["__RequestVerificationToken"] = await HtmlTest.TokenAsync(client, path);
        return form;
    }

    private static async Task<HttpResponseMessage> SetBlacklistAsync(
        HttpClient client,
        int productoId,
        bool isBlacklisted,
        string returnUrl)
    {
        var form = new Dictionary<string, string>
        {
            ["isBlacklisted"] = isBlacklisted ? "true" : "false",
            ["returnUrl"] = returnUrl,
            ["__RequestVerificationToken"] = await HtmlTest.TokenAsync(client, $"/Productos/Edit/{productoId}"),
        };
        return await client.PostAsync($"/Productos/SetBlacklist/{productoId}", new FormUrlEncodedContent(form));
    }
}
