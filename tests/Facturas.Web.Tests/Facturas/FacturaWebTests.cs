using System.Net;
using System.Text.RegularExpressions;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Timbrado;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class FacturaWebTests
{
    [Fact]
    public async Task Creating_a_draft_opens_an_empty_editor()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var draftId = await CreateDraftAsync(client);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Contains("Borrador de factura", html);
        Assert.Contains("El borrador no tiene Conceptos", html);
        Assert.Contains("0.00", html);
    }

    [Fact]
    public async Task Adding_a_concept_calculates_totals_and_editing_or_removing_it_recalculates_them()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id, "3", "10.005");

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Martillo", html);
        Assert.Contains("30.02", html);
        Assert.Contains("4.80", html);
        Assert.Contains("34.82", html);

        var conceptId = Regex.Match(html, "name=\"conceptId\" value=\"([^\"]+)\"").Groups[1].Value;
        var update = await PostFormAsync(client, $"/Facturas/UpdateConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["conceptId"] = conceptId,
            ["quantity"] = "4",
            ["unitValue"] = "10.005",
        });
        Assert.Equal(HttpStatusCode.Redirect, update.StatusCode);

        html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("40.02", html);
        Assert.Contains("6.40", html);
        Assert.Contains("46.42", html);

        var remove = await PostFormAsync(client, $"/Facturas/RemoveConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["conceptId"] = conceptId,
        });
        Assert.Equal(HttpStatusCode.Redirect, remove.StatusCode);

        html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("El borrador no tiene Conceptos", html);
    }

    [Fact]
    public async Task Manual_invoice_selector_shows_sku_and_description_and_filters_by_either()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(factory, sku: "MARTILLO", description: "Martillo de acero");
        await TestSeed.ProductoAsync(factory, sku: "DESTORNILLADOR", description: "Destornillador plano");
        await TestSeed.ProductoAsync(factory, sku: "BATERIA", description: "Batería recargable");
        var draftId = await CreateDraftAsync(client);

        var all = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("name=\"NewConcept.ProductoId\"", all);
        Assert.Contains("MARTILLO — Martillo de acero", all);
        Assert.Contains("DESTORNILLADOR — Destornillador plano", all);

        var bySku = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}?search=martillo"));
        Assert.Contains("MARTILLO — Martillo de acero", bySku);
        Assert.DoesNotContain("DESTORNILLADOR — Destornillador plano", bySku);

        var byDescription = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}?search=plano"));
        Assert.Contains("DESTORNILLADOR — Destornillador plano", byDescription);
        Assert.DoesNotContain("MARTILLO — Martillo de acero", byDescription);

        var withAccents = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}?search=BATERÍA"));
        Assert.Contains("BATERIA — Batería recargable", withAccents);
        Assert.DoesNotContain("MARTILLO — Martillo de acero", withAccents);
    }

    [Fact]
    public async Task Blacklisted_productos_do_not_appear_in_the_manual_invoice_selector()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await TestSeed.ProductoAsync(factory, sku: "MARTILLO", description: "Martillo de acero");
        await TestSeed.ProductoAsync(factory, sku: "BATERIA", description: "Batería recargable", blacklisted: true);
        var draftId = await CreateDraftAsync(client);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Contains("MARTILLO — Martillo de acero", html);
        Assert.DoesNotContain("BATERIA — Batería recargable", html);
    }

    [Fact]
    public async Task Posting_a_blacklisted_producto_as_a_concept_is_rejected()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var producto = await TestSeed.ProductoAsync(factory, blacklisted: true);
        var draftId = await CreateDraftAsync(client);

        var response = await PostFormAsync(client, $"/Facturas/AddConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["NewConcept.ProductoId"] = producto.Id.ToString(),
            ["NewConcept.Quantity"] = "1",
            ["NewConcept.UnitValue"] = "100",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("El Producto está en lista negra y no se puede facturar.", html);
        Assert.Contains("El borrador no tiene Conceptos", html);
    }

    [Fact]
    public async Task Adding_a_concept_from_the_catalog_preloads_product_fiscal_data_and_keeps_quantity_and_price_editable()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var producto = await TestSeed.ProductoAsync(
            factory,
            sku: "TALADRO",
            description: "Taladro inalámbrico",
            productSatKey: "43221703",
            unitKey: "E48");
        var draftId = await CreateDraftAsync(client);

        await AddConceptAsync(client, draftId, producto.Id, "2", "50");

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("Taladro inalámbrico", html);
        Assert.Contains("43221703", html);
        Assert.Contains("E48", html);
        Assert.Contains("Pieza", html);
        Assert.Contains("100.00", html);
        Assert.Contains("16.00", html);
        Assert.Contains("116.00", html);
        Assert.Contains("name=\"quantity\"", html);
        Assert.Contains("name=\"unitValue\"", html);
    }

    [Fact]
    public async Task Stamping_an_empty_draft_says_which_data_is_missing()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SeedEmisorAsync(factory);
        var draftId = await CreateDraftAsync(client);

        var response = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        var html = await HtmlTest.ReadHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Selecciona un Cliente antes de timbrar.", html);
        Assert.Contains("Agrega al menos un Concepto antes de timbrar.", html);
    }

    [Fact]
    public async Task Stamping_without_emisor_keeps_the_draft_and_explains_what_is_missing()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory, withEmisor: false);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id, "1", "100");

        var response = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        var html = await HtmlTest.ReadHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Configura los datos del Emisor antes de timbrar.", html);
        Assert.Contains("Martillo", html);
    }

    [Fact]
    public async Task A_complete_draft_stamps_and_appears_in_the_history()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id, "1", "100");

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);

        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        Assert.Matches("/Facturas/Issued/\\d+", stamp.Headers.Location!.ToString());

        var issued = await HtmlTest.ReadHtmlAsync(await client.GetAsync(stamp.Headers.Location));
        Assert.Contains("UUID", issued);
        Assert.Contains("Folio", issued);
        Assert.Contains("SIM-", issued);
        Assert.Contains("Comercializadora del Valle, S.A. de C.V.", issued);
        Assert.Contains("116.00", issued);

        var history = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));
        Assert.Contains("Comercializadora del Valle, S.A. de C.V.", history);
        Assert.Contains("SIM-", history);
        Assert.Contains("116.00", history);

        var deletedDraft = await client.GetAsync($"/Facturas/Edit/{draftId}");
        Assert.Equal(HttpStatusCode.NotFound, deletedDraft.StatusCode);
    }

    [Fact]
    public async Task A_rejected_stamp_keeps_the_draft_and_shows_the_provider_message()
    {
        await using var factory = new FacturasWebFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IStampProvider>(new FixedStampProvider(
                    StampResult.Rejected("Receptor.TaxRegimeCode: El régimen fiscal no corresponde al RFC.")))));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id, "1", "100");

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);

        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        Assert.EndsWith($"/Facturas/Edit/{draftId}", stamp.Headers.Location!.ToString());
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("El régimen fiscal no corresponde al RFC.", html);
        Assert.Contains("Martillo", html);
    }

    [Fact]
    public async Task A_stamped_invoice_can_be_downloaded_as_xml_and_pdf()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id, "1", "100");

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        var issuedId = int.Parse(Regex.Match(stamp.Headers.Location!.ToString(), "/Facturas/Issued/(\\d+)").Groups[1].Value);

        var xml = await client.GetAsync($"/Facturas/DownloadXml/{issuedId}");
        Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
        Assert.Equal("application/xml", xml.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Comprobante", await xml.Content.ReadAsStringAsync());

        var pdf = await client.GetAsync($"/Facturas/DownloadPdf/{issuedId}");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        var pdfBytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdfBytes));
    }

    [Fact]
    public async Task Drafts_with_concepts_survive_a_full_application_restart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-borradores-{Guid.NewGuid():N}.db");
        int draftId;

        await using (var firstRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
        {
            using var client = firstRun.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var cliente = await SeedEmisorAndClienteAsync(firstRun);
            var producto = await TestSeed.ProductoAsync(firstRun);
            draftId = await CreateDraftAsync(client);
            await SetClienteAsync(client, draftId, cliente.Id);
            await AddConceptAsync(client, draftId, producto.Id, "3", "10.005");
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: true))
        {
            using var client = secondRun.CreateClient();
            var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

            Assert.Contains("Martillo", html);
            Assert.Contains("34.82", html);
        }
    }

    [Fact]
    public async Task Issued_invoices_survive_a_full_application_restart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-emitidas-{Guid.NewGuid():N}.db");

        await using (var firstRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
        {
            using var client = firstRun.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var cliente = await SeedEmisorAndClienteAsync(firstRun);
            var producto = await TestSeed.ProductoAsync(firstRun);
            var draftId = await CreateDraftAsync(client);
            await SetClienteAsync(client, draftId, cliente.Id);
            await AddConceptAsync(client, draftId, producto.Id, "1", "100");
            var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
            Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: true))
        {
            using var client = secondRun.CreateClient();
            var history = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));

            Assert.Contains("Comercializadora del Valle, S.A. de C.V.", history);
            Assert.Contains("116.00", history);
        }
    }

    private static async Task<int> CreateDraftAsync(HttpClient client)
    {
        var post = await PostFormAsync(client, "/Facturas/Create", "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var match = Regex.Match(post.Headers.Location!.ToString(), "/Facturas/Edit/(\\d+)");
        Assert.True(match.Success, "La creación del borrador debe redirigir al editor.");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task SetClienteAsync(HttpClient client, int draftId, int clienteId)
    {
        var response = await PostFormAsync(client, $"/Facturas/SetCliente/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["clienteId"] = clienteId.ToString(),
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task AddConceptAsync(HttpClient client, int draftId, int productoId, string quantity, string unitValue)
    {
        var response = await PostFormAsync(client, $"/Facturas/AddConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["NewConcept.ProductoId"] = productoId.ToString(),
            ["NewConcept.Quantity"] = quantity,
            ["NewConcept.UnitValue"] = unitValue,
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        string tokenPath,
        Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await HtmlTest.TokenAsync(client, tokenPath);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    private static async Task SeedEmisorAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEmisorRepository>().SaveAsync(Emisor.Create(new EmisorData(
            Rfc: "ABC120101AB1",
            LegalName: "Distribuidora del Norte, S.A. de C.V.",
            RegimenFiscal: "601",
            ExpeditionPostalCode: "64000",
            Serie: "F")).Value!);
    }

    private static async Task<Cliente> SeedEmisorAndClienteAsync(
        WebApplicationFactory<Program> factory,
        bool withEmisor = true)
    {
        if (withEmisor)
        {
            await SeedEmisorAsync(factory);
        }

        using var scope = factory.Services.CreateScope();
        var cliente = Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;
        await scope.ServiceProvider.GetRequiredService<IClienteRepository>().SaveAsync(cliente);
        return cliente;
    }

    private sealed class FixedStampProvider(StampResult result) : IStampProvider
    {
        public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

        public Task<StampResult> StampAsync(StampRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(result);

        public Task<Result<StampFile>> DownloadXmlAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<StampFile>> DownloadPdfAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
