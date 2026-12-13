using System.Net;
using System.Text.RegularExpressions;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Emisores;
using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class InvoiceEmailWebTests
{
    [Fact]
    public async Task Sending_an_invoice_by_email_uses_the_client_email_and_records_the_result()
    {
        var provider = new SimulatedStampProvider(canSendEmail: true);
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var issuedPath = await StampInvoiceAsync(factory, client, email: "cliente@example.com");

        var before = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("Enviar por correo a cliente@example.com", before);
        Assert.Contains("Todavía no se ha enviado por correo.", before);

        var send = await PostFormAsync(client, SendEmailPath(issuedPath), "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);

        var after = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("La factura se envió por correo a cliente@example.com.", after);
        Assert.DoesNotContain("Todavía no se ha enviado por correo.", after);

        var sent = Assert.Single(provider.SentEmails);
        Assert.Equal("cliente@example.com", sent.Email);
        Assert.False(string.IsNullOrWhiteSpace(sent.ProviderInvoiceId));
    }

    [Fact]
    public async Task A_client_without_email_cannot_be_sent_and_the_detail_explains_what_is_missing()
    {
        var provider = new SimulatedStampProvider(canSendEmail: true);
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var issuedPath = await StampInvoiceAsync(factory, client, email: string.Empty);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("El Cliente no tiene correo registrado.", detail);
        Assert.DoesNotContain("Enviar por correo a", detail);

        var send = await PostFormAsync(client, SendEmailPath(issuedPath), "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);

        var after = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("El Cliente no tiene correo registrado.", after);
        Assert.Empty(provider.SentEmails);
        Assert.Contains("Todavía no se ha enviado por correo.", after);
    }

    [Fact]
    public async Task A_provider_without_email_capability_warns_and_offers_the_downloads()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var issuedPath = await StampInvoiceAsync(factory, client, email: "cliente@example.com");

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("no permite enviar correo", detail);
        Assert.Contains("Descargar XML", detail);
        Assert.Contains("Descargar PDF", detail);
        Assert.DoesNotContain("Enviar por correo a", detail);

        var send = await PostFormAsync(client, SendEmailPath(issuedPath), "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);

        var after = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("no permite enviar correo", after);
        Assert.Contains("Descargar XML", after);
        Assert.Contains("Descargar PDF", after);
    }

    [Fact]
    public async Task A_failed_send_is_recorded_and_shown_in_the_detail_with_the_reason()
    {
        var provider = new FailingEmailProvider("El buzón del Cliente rechazó el mensaje.");
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var issuedPath = await StampInvoiceAsync(factory, client, email: "cliente@example.com");

        var send = await PostFormAsync(client, SendEmailPath(issuedPath), "/Facturas", []);
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);

        var after = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("No se pudo enviar la factura por correo.", after);
        Assert.Contains("El buzón del Cliente rechazó el mensaje.", after);

        var reloaded = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));
        Assert.Contains("El buzón del Cliente rechazó el mensaje.", reloaded);
    }

    [Fact]
    public async Task Email_delivery_result_survives_a_full_application_restart()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"facturas-correo-{Guid.NewGuid():N}.db");
        string issuedPath;

        await using (var firstRun = WithProvider(
            new SimulatedStampProvider(canSendEmail: true),
            new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false)))
        {
            using var client = firstRun.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            issuedPath = await StampInvoiceAsync(firstRun, client, email: "cliente@example.com");

            var send = await PostFormAsync(client, SendEmailPath(issuedPath), "/Facturas", []);
            Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: true))
        {
            using var client = secondRun.CreateClient();
            var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync(issuedPath));

            Assert.Contains("La factura se envió por correo a cliente@example.com.", detail);
        }
    }

    private static WebApplicationFactory<Program> WithProvider(IStampProvider provider) =>
        WithProvider(provider, new FacturasWebFactory());

    private static WebApplicationFactory<Program> WithProvider(
        IStampProvider provider,
        WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton(provider)));

    private static async Task<string> StampInvoiceAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client,
        string email)
    {
        await SeedEmisorAsync(factory);
        var cliente = await SeedClienteAsync(factory, email);
        var producto = await TestSeed.ProductoAsync(factory);
        var draftId = await CreateDraftAsync(client);
        await SetClienteAsync(client, draftId, cliente.Id);
        await AddConceptAsync(client, draftId, producto.Id);

        var stamp = await PostFormAsync(client, $"/Facturas/Stamp/{draftId}", $"/Facturas/Edit/{draftId}", []);
        Assert.Equal(HttpStatusCode.Redirect, stamp.StatusCode);
        Assert.Matches("/Facturas/Issued/\\d+", stamp.Headers.Location!.ToString());
        return stamp.Headers.Location!.ToString();
    }

    private static string SendEmailPath(string issuedPath) =>
        issuedPath.Replace("/Issued/", "/SendEmail/", StringComparison.Ordinal);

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

    private static async Task<Cliente> SeedClienteAsync(WebApplicationFactory<Program> factory, string email)
    {
        using var scope = factory.Services.CreateScope();
        var cliente = Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: email)).Value!;
        await scope.ServiceProvider.GetRequiredService<IClienteRepository>().SaveAsync(cliente);
        return cliente;
    }

    /// <summary>
    /// Proveedor que timbra como el doble simulado y declara correo, pero rechaza el envío.
    /// </summary>
    private sealed class FailingEmailProvider(string reason) : IStampProvider
    {
        private readonly SimulatedStampProvider _inner = new(canSendEmail: true);

        public StampProviderCapabilities Capabilities => _inner.Capabilities;

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) =>
            _inner.StampAsync(request, idempotencyKey, cancellationToken);

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            _inner.FindStampedAsync(criteria, cancellationToken);

        public Task<StampResult> StampPaymentAsync(
            PaymentStampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) =>
            _inner.StampPaymentAsync(request, idempotencyKey, cancellationToken);

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            _inner.FindStampedPaymentAsync(criteria, cancellationToken);

        public Task<Result<StampFile>> DownloadXmlAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            _inner.DownloadXmlAsync(providerInvoiceId, cancellationToken);

        public Task<Result<StampFile>> DownloadPdfAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            _inner.DownloadPdfAsync(providerInvoiceId, cancellationToken);

        public Task<Result> SendEmailAsync(
            string providerInvoiceId,
            string email,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure([new ValidationError("Correo", reason)]));

        public Task<CancellationProviderResult> CancelAsync(
            string providerInvoiceId,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default) =>
            _inner.CancelAsync(providerInvoiceId, reasonCode, replacementUuid, cancellationToken);

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            _inner.GetStatusAsync(providerInvoiceId, cancellationToken);
    }
}
