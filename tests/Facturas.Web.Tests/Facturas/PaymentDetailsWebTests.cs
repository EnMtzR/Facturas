using System.Net;
using System.Text.RegularExpressions;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;
using Fiscalapi.Common;
using Fiscalapi.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class PaymentDetailsWebTests
{
    [Fact]
    public async Task The_editor_shows_the_operation_tax_details_preloaded_for_a_manual_draft()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var draftId = await CreateDraftAsync(client);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));

        Assert.Contains("Datos fiscales de la operación", html);
        Assert.Contains("name=\"useCfdi\"", html);
        Assert.Contains("name=\"paymentFormCode\"", html);
        Assert.Contains("name=\"paymentMethodCode\"", html);
        Assert.Contains("name=\"paymentConditions\"", html);
        Assert.Contains("value=\"01\" selected", html);
        Assert.Contains("value=\"PUE\" selected", html);
        Assert.Contains("value=\"G03\" selected", html);
    }

    [Fact]
    public async Task Saving_installments_without_conditions_is_rejected_and_names_the_field()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var draftId = await CreateDraftAsync(client);

        var response = await PostFormAsync(client, $"/Facturas/SetPaymentDetails/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["useCfdi"] = "G03",
            ["paymentFormCode"] = "01",
            ["paymentMethodCode"] = "PPD",
            ["paymentConditions"] = "",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Contains("El método de pago «PPD — Pago en parcialidades o diferido» exige capturar las Condiciones de pago.", html);
        Assert.Contains("value=\"PUE\" selected", html);
    }

    [Fact]
    public async Task Saving_payment_details_keeps_them_and_changing_the_client_no_longer_overrides_the_cfdi_use()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedClienteAsync(factory, useCfdi: "G03");
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);

        var saved = await PostFormAsync(client, $"/Facturas/SetPaymentDetails/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["useCfdi"] = "G03",
            ["paymentFormCode"] = "03",
            ["paymentMethodCode"] = "PPD",
            ["paymentConditions"] = "Pago en 2 parcialidades",
        });
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Equal("03", SelectedValue(html, "paymentFormCode"));
        Assert.Equal("PPD", SelectedValue(html, "paymentMethodCode"));
        Assert.Contains("Pago en 2 parcialidades", html);

        // El Cliente cambia pero el uso de CFDI ya elegido se queda.
        var other = await SeedClienteAsync(factory, useCfdi: "G01", rfc: "ABC120101AB1");
        await SetClienteAsync(client, draftId, other.Id);

        html = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Edit/{draftId}"));
        Assert.Equal("G03", SelectedValue(html, "useCfdi"));
    }

    [Fact]
    public async Task Stamping_a_draft_whose_cfdi_use_differs_from_the_client_is_blocked_before_calling_the_provider()
    {
        var provider = new RecordingStampProvider();
        await using var factory = new FacturasWebFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IStampProvider>(provider)));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SeedEmisorAsync(factory);
        var cliente = await SeedClienteAsync(factory, useCfdi: "G03");
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id);

        await PostFormAsync(client, $"/Facturas/SetPaymentDetails/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["useCfdi"] = "G01",
            ["paymentFormCode"] = "01",
            ["paymentMethodCode"] = "PUE",
            ["paymentConditions"] = "",
        });

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);

        Assert.Equal(HttpStatusCode.OK, stamp.StatusCode);
        var html = await HtmlTest.ReadHtmlAsync(stamp);
        Assert.Contains("El uso de CFDI del borrador no coincide con el del Cliente.", html);
        Assert.Null(provider.LastRequest);
    }

    [Fact]
    public async Task Stamping_sends_the_operation_tax_details_to_the_provider()
    {
        var provider = new RecordingStampProvider();
        await using var factory = new FacturasWebFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IStampProvider>(provider)));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SeedEmisorAsync(factory);
        var cliente = await SeedClienteAsync(factory, useCfdi: "G03");
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id);
        await PostFormAsync(client, $"/Facturas/SetPaymentDetails/{draftId}", $"/Facturas/Edit/{draftId}", new()
        {
            ["useCfdi"] = "G03",
            ["paymentFormCode"] = "03",
            ["paymentMethodCode"] = "PPD",
            ["paymentConditions"] = "Pago en 2 parcialidades",
        });

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);

        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        Assert.Matches("/Facturas/Issued/\\d+", stamp.Headers.Location!.ToString());
        var request = Assert.IsType<StampRequest>(provider.LastRequest);
        Assert.Equal("03", request.PaymentFormCode);
        Assert.Equal("PPD", request.PaymentMethodCode);
        Assert.Equal("Pago en 2 parcialidades", request.PaymentConditions);

        var issued = await HtmlTest.ReadHtmlAsync(await client.GetAsync(stamp.Headers.Location));
        Assert.Contains("03", issued);
        Assert.Contains("Transferencia electrónica de fondos", issued);
        Assert.Contains("PPD", issued);
        Assert.Contains("Pago en 2 parcialidades", issued);
    }

    private static string SelectedValue(string html, string name)
    {
        var pattern = $"<select[^>]*id=\"{name}\"[^>]*>.*?<option value=\"([^\"]+)\"[^>]*selected[^>]*>";
        return Regex.Match(html, pattern, RegexOptions.Singleline).Groups[1].Value;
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

    private static async Task<Cliente> SeedClienteAsync(
        WebApplicationFactory<Program> factory,
        string useCfdi,
        string rfc = "XAXX010101000")
    {
        using var scope = factory.Services.CreateScope();
        var cliente = Cliente.Create(new ClienteData(
            Rfc: rfc,
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: useCfdi,
            Email: "cliente@example.com")).Value!;
        await scope.ServiceProvider.GetRequiredService<IClienteRepository>().SaveAsync(cliente);
        return cliente;
    }

    private sealed class RecordingStampProvider : IStampProvider
    {
        public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

        public StampRequest? LastRequest { get; private set; }

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(StampResult.Stamped("UUID-1", "F-1", "provider-1"));
        }

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampResult?>.Success(null));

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
    }
}
