using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class InvoiceHistoryWebTests
{
    [Fact]
    public async Task The_history_shows_date_folio_cliente_total_and_status()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (cliente, _) = await SeedEmisorAndClienteAsync(factory);
        var issuedPath = await StampInvoiceAsync(factory, client, cliente);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));

        Assert.Contains(DateTime.Now.ToString("yyyy-MM-dd"), html);
        Assert.Contains("SIM-", html);
        Assert.Contains("Comercializadora del Valle, S.A. de C.V.", html);
        Assert.Contains("116.00", html);
        Assert.Contains("Timbrada", html);
        Assert.Contains(issuedPath, html);
    }

    [Fact]
    public async Task The_history_filters_by_date_range_including_both_ends()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var (cliente, _) = await SeedEmisorAndClienteAsync(factory);
        var first = await SeedIssuedAsync(factory, cliente, "F-FIRST", new DateTime(2026, 11, 30, 18, 0, 0));
        await SeedIssuedAsync(factory, cliente, "F-INSIDE", new DateTime(2026, 12, 1, 8, 30, 0));
        await SeedIssuedAsync(factory, cliente, "F-LAST", new DateTime(2026, 12, 7, 23, 59, 0));
        var after = await SeedIssuedAsync(factory, cliente, "F-AFTER", new DateTime(2026, 12, 8, 0, 0, 0));

        var html = await HtmlTest.ReadHtmlAsync(
            await client.GetAsync("/Facturas?from=2026-12-01&to=2026-12-07"));

        Assert.Contains("F-INSIDE", html);
        Assert.Contains("F-LAST", html);
        Assert.DoesNotContain($"/Facturas/Issued/{first.Id}", html);
        Assert.DoesNotContain($"/Facturas/Issued/{after.Id}", html);
        Assert.DoesNotContain("Todavía no hay facturas emitidas.", html);
    }

    [Fact]
    public async Task The_history_filters_by_cliente()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var (cliente, otro) = await SeedEmisorAndClienteAsync(factory);
        await SeedIssuedAsync(factory, cliente, "F-MIO", DateTime.Now);
        var ajeno = await SeedIssuedAsync(factory, otro, "F-AJENO", DateTime.Now);

        var html = await HtmlTest.ReadHtmlAsync(
            await client.GetAsync($"/Facturas?clienteId={cliente.Id}"));

        Assert.Contains("F-MIO", html);
        Assert.DoesNotContain($"/Facturas/Issued/{ajeno.Id}", html);
    }

    [Fact]
    public async Task The_history_says_when_no_invoice_matches_the_filters()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var (cliente, _) = await SeedEmisorAndClienteAsync(factory);
        await SeedIssuedAsync(factory, cliente, "F-FUERA", new DateTime(2026, 11, 1));

        var html = await HtmlTest.ReadHtmlAsync(
            await client.GetAsync("/Facturas?from=2026-12-01&to=2026-12-31"));

        Assert.Contains("No hay documentos que coincidan con los filtros.", html);
        Assert.DoesNotContain("F-FUERA", html);
    }

    [Fact]
    public async Task The_detail_shows_concepts_with_amounts_and_taxes()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (cliente, _) = await SeedEmisorAndClienteAsync(factory);
        var issuedPath = await StampInvoiceAsync(factory, client, cliente);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));

        Assert.Contains("Martillo de acero", html);
        Assert.Contains("Pieza", html);
        Assert.Contains("100.00", html);
        Assert.Contains("16.00", html);
        Assert.Contains("116.00", html);
        Assert.Contains("Descargar XML", html);
        Assert.Contains("Descargar PDF", html);
    }

    [Fact]
    public async Task The_detail_shows_the_uuid_of_the_source_cfdi()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (cliente, _) = await SeedEmisorAndClienteAsync(factory);
        var draftId = await LoadCfdiAsync(client, SourceCfdiXml("ORIGIN-UUID-123"));
        await SetClienteAsync(client, draftId, cliente.Id);
        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync(stamp.Headers.Location));

        Assert.Contains("CFDI de origen", html);
        Assert.Contains("ORIGIN-UUID-123", html);
    }

    [Fact]
    public async Task An_uncertain_invoice_appears_marked_and_offers_no_downloads()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var (cliente, _) = await SeedEmisorAndClienteAsync(factory);
        var draftId = await SeedUncertainDraftAsync(factory, cliente);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));

        Assert.Contains("En duda", html);
        Assert.Contains("Comercializadora del Valle, S.A. de C.V.", html);
        Assert.Contains("116.00", html);
        Assert.Contains($"/Facturas/Edit/{draftId}", html);
        Assert.DoesNotContain("/Facturas/DownloadXml/", html);
        Assert.DoesNotContain("/Facturas/DownloadPdf/", html);
    }

    [Fact]
    public async Task An_uncertain_invoice_is_filtered_by_its_stamp_attempt_date_and_cliente()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var (cliente, otro) = await SeedEmisorAndClienteAsync(factory);
        var attemptAt = DateTime.Today.AddDays(-30);
        await SeedUncertainDraftAsync(factory, cliente, attemptAt);

        var onAttemptDate = await HtmlTest.ReadHtmlAsync(await client.GetAsync(
            $"/Facturas?from={attemptAt:yyyy-MM-dd}&to={attemptAt:yyyy-MM-dd}&clienteId={cliente.Id}"));
        Assert.Contains("En duda", onAttemptDate);
        Assert.Contains("116.00", onAttemptDate);

        var onDraftCreationDate = await HtmlTest.ReadHtmlAsync(await client.GetAsync(
            $"/Facturas?from={DateTime.Today:yyyy-MM-dd}&to={DateTime.Today:yyyy-MM-dd}&clienteId={cliente.Id}"));
        Assert.Contains("No hay documentos que coincidan con los filtros.", onDraftCreationDate);

        var otherCliente = await HtmlTest.ReadHtmlAsync(
            await client.GetAsync($"/Facturas?clienteId={otro.Id}"));
        Assert.Contains("No hay documentos que coincidan con los filtros.", otherCliente);
    }

    private static async Task<(Cliente Cliente, Cliente Otro)> SeedEmisorAndClienteAsync(
        WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEmisorRepository>().SaveAsync(Emisor.Create(new EmisorData(
            Rfc: "ABC120101AB1",
            LegalName: "Distribuidora del Norte, S.A. de C.V.",
            RegimenFiscal: "601",
            ExpeditionPostalCode: "64000",
            Serie: "F")).Value!);

        var repository = scope.ServiceProvider.GetRequiredService<IClienteRepository>();
        var cliente = Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;
        await repository.SaveAsync(cliente);

        var otro = Cliente.Create(new ClienteData(
            Rfc: "ABC120101AB1",
            LegalName: "Otro Cliente, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "otro@example.com")).Value!;
        await repository.SaveAsync(otro);

        return (cliente, otro);
    }

    private static async Task<IssuedInvoice> SeedIssuedAsync(
        WebApplicationFactory<Program> factory,
        Cliente cliente,
        string folio,
        DateTime issuedAt)
    {
        var draft = DraftInvoice.Create(issuedAt);
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo de acero", 1m, 100m, 0.16m));
        var invoice = IssuedInvoice.Create(
            draft,
            cliente,
            StampResult.Stamped(Guid.NewGuid().ToString(), folio, $"provider-{folio}"),
            issuedAt).Value!;

        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIssuedInvoiceRepository>().AddAsync(invoice);
        return invoice;
    }

    private static async Task<int> SeedUncertainDraftAsync(
        WebApplicationFactory<Program> factory,
        Cliente cliente,
        DateTime? attemptAt = null)
    {
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IDraftInvoiceRepository>();
        var draft = await repository.CreateAsync();
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo de acero", 1m, 100m, 0.16m));
        draft.MarkStampUncertain();
        await repository.SaveAsync(draft);

        if (attemptAt is DateTime attemptDate)
        {
            await scope.ServiceProvider.GetRequiredService<IStampAttemptRepository>().AddAsync(
                StampAttempt.Start(draft.Id, Guid.NewGuid(), "{}", attemptDate));
        }

        return draft.Id;
    }

    private static async Task<string> StampInvoiceAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client,
        Cliente cliente)
    {
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        var add = await PostFormAsync(client, $"/Facturas/AddConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["NewConcept.ProductoId"] = producto.Id.ToString(),
            ["NewConcept.Quantity"] = "1",
            ["NewConcept.UnitValue"] = "100",
        });
        Assert.Equal(HttpStatusCode.Redirect, add.StatusCode);

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        Assert.Matches("/Facturas/Issued/\\d+", stamp.Headers.Location!.ToString());
        return stamp.Headers.Location.ToString();
    }

    private static async Task<int> CreateDraftAsync(HttpClient client)
    {
        var post = await PostFormAsync(client, "/Facturas/Create", "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        return int.Parse(Regex.Match(post.Headers.Location!.ToString(), "/Facturas/Edit/(\\d+)").Groups[1].Value);
    }

    private static async Task SetClienteAsync(HttpClient client, int draftId, int clienteId)
    {
        var response = await PostFormAsync(client, $"/Facturas/SetCliente/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["clienteId"] = clienteId.ToString(),
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<int> LoadCfdiAsync(HttpClient client, string xml)
    {
        var token = await HtmlTest.TokenAsync(client, "/Facturas");
        using var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes(xml)), "file", "cfdi.xml" },
        };
        var response = await client.PostAsync("/Facturas/LoadCfdi", content);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return int.Parse(Regex.Match(response.Headers.Location!.ToString(), "/Facturas/Edit/(\\d+)").Groups[1].Value);
    }

    private static string SourceCfdiXml(string uuid) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4"
            xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital"
            Version="4.0" TipoDeComprobante="I">
          <cfdi:Conceptos>
            <cfdi:Concepto ClaveProdServ="43221703" NoIdentificacion="ANT2" Cantidad="1"
                ClaveUnidad="H87" Unidad="Pieza" Descripcion="Antena" ValorUnitario="100" />
          </cfdi:Conceptos>
          <cfdi:Complemento>
            <tfd:TimbreFiscalDigital Version="1.1" UUID="{uuid}" />
          </cfdi:Complemento>
        </cfdi:Comprobante>
        """;

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        string tokenPath,
        Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await HtmlTest.TokenAsync(client, tokenPath);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }
}
