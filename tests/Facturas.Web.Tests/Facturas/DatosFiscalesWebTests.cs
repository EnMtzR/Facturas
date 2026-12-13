using System.Net;
using System.Text.Json;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class DatosFiscalesWebTests
{
    [Fact]
    public async Task The_fiscal_data_card_renders_the_initial_values_and_disables_cfdi_use_without_cliente()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var draftId = await CreateDraftAsync(client);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Contains("Datos fiscales de esta factura", html);
        Assert.Contains("id=\"metodoPago\"", html);
        Assert.Contains("PUE — Pago en una sola exhibición", html);
        Assert.Contains("01 — Efectivo", html);
        Assert.Contains("MXN — Peso mexicano", html);
        Assert.Contains("Asigna un Cliente primero", html);
        Assert.Matches("<select id=\"usoCfdi\"[^>]*disabled", html);
        Assert.Matches("<div class=\"col-md-4 d-none\" id=\"tipoCambioGroup\"", html);
        Assert.Contains("Con PPD el complemento de pago se emite desde", html);
        Assert.DoesNotContain("todavía no lo hace", html);
    }

    [Fact]
    public async Task Assigning_a_cliente_seeds_the_cfdi_use_and_keeps_the_operation_data()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var draftId = await CreateDraftAsync(client);

        await UpdateFiscalAsync(client, draftId, "paymentMethod", "PPD");
        await UpdateFiscalAsync(client, draftId, "currency", "USD");
        await UpdateFiscalAsync(client, draftId, "exchangeRate", "17.5");
        await SetClienteAsync(client, draftId, cliente.Id);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Matches("<option value=\"G03\"[^>]*selected", html);
        Assert.Contains("PPD — Pago en parcialidades o diferido", html);
        Assert.Matches("<select id=\"formaPago\"[^>]*disabled", html);
        Assert.Contains("USD — Dólar estadounidense", html);
        Assert.Contains("value=\"17.5\"", html);
    }

    [Fact]
    public async Task Fiscal_data_is_saved_by_ajax_and_returns_json()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);

        var payment = await UpdateFiscalAsync(client, draftId, "paymentMethod", "PPD");
        Assert.Equal(HttpStatusCode.OK, payment.StatusCode);
        var paymentJson = JsonDocument.Parse(await payment.Content.ReadAsStringAsync()).RootElement;
        Assert.True(paymentJson.GetProperty("success").GetBoolean());
        Assert.Equal("PPD", paymentJson.GetProperty("metodoPago").GetString());
        Assert.Equal("99", paymentJson.GetProperty("formaPago").GetString());

        var use = await UpdateFiscalAsync(client, draftId, "cfdiUse", "I08");
        var useJson = JsonDocument.Parse(await use.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("I08", useJson.GetProperty("usoCfdi").GetString());

        var currency = await UpdateFiscalAsync(client, draftId, "currency", "USD");
        var currencyJson = JsonDocument.Parse(await currency.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("USD", currencyJson.GetProperty("moneda").GetString());

        var exchange = await UpdateFiscalAsync(client, draftId, "exchangeRate", "17.456789");
        var exchangeJson = JsonDocument.Parse(await exchange.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(17.456789m, exchangeJson.GetProperty("tipoCambio").GetDecimal());

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("value=\"17.456789\"", html);
        Assert.Contains("I08 — Otra maquinaria y equipo", html);
    }

    [Fact]
    public async Task An_invalid_exchange_rate_returns_a_spanish_error_and_is_not_saved()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var draftId = await CreateDraftAsync(client);
        await UpdateFiscalAsync(client, draftId, "currency", "USD");

        var response = await UpdateFiscalAsync(client, draftId, "exchangeRate", "0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("success").GetBoolean());
        var error = json.GetProperty("errors")[0];
        Assert.Equal(nameof(DraftInvoice.TipoCambio), error.GetProperty("field").GetString());
        Assert.Contains("mayor que cero", error.GetProperty("message").GetString());

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Matches("id=\"tipoCambio\"[^>]*value=\"\"", html);
    }

    [Fact]
    public async Task Stamping_with_a_foreign_currency_without_exchange_rate_is_blocked()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id);
        await UpdateFiscalAsync(client, draftId, "currency", "USD");

        var response = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(response);
        Assert.Contains("Captura el tipo de cambio antes de timbrar.", html);
        Assert.Contains("Martillo", html);
    }

    [Fact]
    public async Task Totals_show_the_currency_code_in_the_draft_detail_and_history()
    {
        var provider = new CapturingStampProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id);

        await UpdateFiscalAsync(client, draftId, "paymentMethod", "PPD");
        await UpdateFiscalAsync(client, draftId, "cfdiUse", "I08");
        await UpdateFiscalAsync(client, draftId, "currency", "USD");
        await UpdateFiscalAsync(client, draftId, "exchangeRate", "17.5");

        var draftHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("USD 116.00", draftHtml);

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);

        Assert.NotNull(provider.LastRequest);
        Assert.Equal("99", provider.LastRequest!.PaymentFormCode);
        Assert.Equal("PPD", provider.LastRequest.PaymentMethodCode);
        Assert.Equal("I08", provider.LastRequest.CfdiUseCode);
        Assert.Equal("USD", provider.LastRequest.CurrencyCode);
        Assert.Equal(17.5m, provider.LastRequest.ExchangeRate);

        var issuedHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync(stamp.Headers.Location));
        Assert.Contains("Datos fiscales", issuedHtml);
        Assert.Contains("PPD — Pago en parcialidades o diferido", issuedHtml);
        Assert.Contains("99 — Por definir", issuedHtml);
        Assert.Contains("I08 — Otra maquinaria y equipo", issuedHtml);
        Assert.Contains("USD — Dólar estadounidense", issuedHtml);
        Assert.Contains("17.5", issuedHtml);
        Assert.Contains("USD 116.00", issuedHtml);

        var history = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));
        Assert.Contains("USD 116.00", history);
    }

    [Fact]
    public async Task Changing_the_cfdi_use_never_writes_to_the_cliente_and_survives_reopening()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);

        var response = await UpdateFiscalAsync(client, draftId, "cfdiUse", "I08");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await client.GetAsync($"/Facturas/Edit/{draftId}");
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Matches("<option value=\"I08\"[^>]*selected", html);
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IClienteRepository>();
        var storedCliente = await repository.GetAsync(cliente.Id);
        Assert.Equal("G03", storedCliente!.UsoCfdi);
    }

    [Fact]
    public async Task An_existing_draft_without_cfdi_use_is_seeded_from_its_cliente_on_first_open()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var draftId = await CreateDraftAsync(client);

        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FacturasDbContext>();
            var record = await context.DraftInvoices.FindAsync(draftId);
            record!.ClienteId = cliente.Id;
            record.UsoCfdi = null;
            await context.SaveChangesAsync();
        }

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Matches("<option value=\"G03\"[^>]*selected", html);
        using var verifyScope = factory.Services.CreateScope();
        var verifyContext = verifyScope.ServiceProvider.GetRequiredService<FacturasDbContext>();
        var reopened = await verifyContext.DraftInvoices.FindAsync(draftId);
        Assert.Equal("G03", reopened!.UsoCfdi);
    }

    [Fact]
    public async Task Stamping_is_blocked_when_the_draft_has_a_cliente_but_no_cfdi_use()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await AddConceptAsync(client, draftId, producto.Id);

        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FacturasDbContext>();
            var record = await context.DraftInvoices.FindAsync(draftId);
            record!.ClienteId = cliente.Id;
            record.UsoCfdi = null;
            await context.SaveChangesAsync();
        }

        var response = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", "/Facturas", []);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(response);
        Assert.Contains("Selecciona un Uso de CFDI antes de timbrar.", html);
        Assert.Contains("Martillo", html);
    }

    private static async Task<int> CreateDraftAsync(HttpClient client)
    {
        var post = await PostFormAsync(client, "/Facturas/Create", "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var match = System.Text.RegularExpressions.Regex.Match(
            post.Headers.Location!.ToString(),
            "/Facturas/Edit/(\\d+)");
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

    private static async Task AddConceptAsync(HttpClient client, int draftId, int productoId)
    {
        var response = await PostFormAsync(client, $"/Facturas/AddConcept/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["NewConcept.ProductoId"] = productoId.ToString(),
            ["NewConcept.Quantity"] = "1",
            ["NewConcept.UnitValue"] = "100",
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> UpdateFiscalAsync(
        HttpClient client,
        int draftId,
        string field,
        string value)
    {
        var token = await HtmlTest.TokenAsync(client, $"/Facturas/Edit/{draftId}");
        return await client.PostAsync(
            $"/Facturas/UpdateFiscalData/{draftId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["field"] = field,
                ["value"] = value,
                ["__RequestVerificationToken"] = token,
            }));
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

    private static WebApplicationFactory<Program> WithProvider(IStampProvider provider) =>
        new FacturasWebFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton(provider)));

    private static async Task<Cliente> SeedEmisorAndClienteAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEmisorRepository>().SaveAsync(Emisor.Create(new EmisorData(
            Rfc: "ABC120101AB1",
            LegalName: "Distribuidora del Norte, S.A. de C.V.",
            RegimenFiscal: "601",
            ExpeditionPostalCode: "64000",
            Serie: "F")).Value!);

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

    private sealed class CapturingStampProvider : IStampProvider
    {
        public StampRequest? LastRequest { get; private set; }

        public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(StampResult.Stamped("UUID-USD", "F-USD", "provider-usd"));
        }

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampResult?>.Success(null));

        public Task<StampResult> StampPaymentAsync(
            PaymentStampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<StampFile>> DownloadXmlAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<StampFile>> DownloadPdfAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result> SendEmailAsync(
            string providerInvoiceId,
            string email,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CancellationProviderResult> CancelAsync(
            string providerInvoiceId,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
