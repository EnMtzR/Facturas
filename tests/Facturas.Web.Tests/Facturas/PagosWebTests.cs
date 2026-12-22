using System.Globalization;
using System.Net;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;
using Facturas.Web.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Facturas.Web.Tests.Facturas;

public class PagosWebTests
{
    private static readonly DateTime IssuedAt = new(2026, 12, 10, 10, 0, 0);
    private static readonly DateTime PaymentDate = new(2026, 12, 12);

    [Fact]
    public async Task A_payment_covering_three_invoices_emits_one_complement_and_appears_in_the_history()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoices = new[]
        {
            await SeedIssuedAsync(factory, cliente, "F-1"),
            await SeedIssuedAsync(factory, cliente, "F-2"),
            await SeedIssuedAsync(factory, cliente, "F-3"),
        };

        var redirect = await CreatePaymentAsync(client, cliente, invoices, 348m, emit: true);
        var paymentId = PaymentIdFrom(redirect);

        var request = Assert.Single(provider.PaymentRequests);
        Assert.Equal("MXN", request.CurrencyCode);
        Assert.Equal(348m, request.Total);
        Assert.Equal(3, request.Documents.Count);
        Assert.All(request.Documents, document => Assert.Equal(1, document.Partiality));
        Assert.All(request.Documents, document => Assert.Equal(116m, document.PreviousBalance));
        Assert.All(request.Documents, document => Assert.Equal(116m, document.PaidAmount));
        Assert.All(request.Documents, document => Assert.Equal(0m, document.RemainingBalance));
        Assert.All(request.Documents, document => Assert.Equal(100m, document.TaxBase));

        var payment = await GetStoredPaymentAsync(factory, paymentId);
        Assert.Equal(PaymentStatus.WithComplement, payment.Status);
        Assert.NotNull(payment.ActiveComplement);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Detail/{paymentId}"));
        Assert.Contains("Complemento de pago", detail);
        Assert.Contains(payment.ActiveComplement!.Folio, detail);

        var history = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));
        Assert.Contains("Complemento de pago", history);
        Assert.Contains(payment.ActiveComplement.Folio, history);
        Assert.Contains($"/Pagos/DownloadXml/{paymentId}", history);
        Assert.Contains($"/Pagos/DownloadPdf/{paymentId}", history);

        var xml = await client.GetAsync($"/Pagos/DownloadXml/{paymentId}");
        Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
        Assert.Equal("application/xml", xml.Content.Headers.ContentType!.MediaType);

        using var scope = factory.Services.CreateScope();
        var attempt = await scope.ServiceProvider
            .GetRequiredService<IStampAttemptRepository>()
            .GetLatestForPaymentAsync(paymentId);
        Assert.NotNull(attempt);
        Assert.Equal(StampAttemptStatus.Stamped, attempt!.Status);
        Assert.Equal(paymentId, attempt.PaymentId);
    }

    [Fact]
    public async Task The_paid_sum_must_match_the_total_before_emitting()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoices = new[]
        {
            await SeedIssuedAsync(factory, cliente, "F-1"),
            await SeedIssuedAsync(factory, cliente, "F-2"),
        };

        var redirect = await CreatePaymentAsync(client, cliente, invoices, 100m, emit: true);
        var paymentId = PaymentIdFrom(redirect);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Detail/{paymentId}"));

        Assert.Contains("no coincide con el total", detail);
        Assert.Empty(provider.PaymentRequests);
        var payment = await GetStoredPaymentAsync(factory, paymentId);
        Assert.Equal(PaymentStatus.WithoutComplement, payment.Status);
        Assert.True(payment.CanEdit);
    }

    [Fact]
    public async Task Cancelling_the_complement_returns_the_saldo_to_the_invoices_and_allows_reemitting()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoices = new[]
        {
            await SeedIssuedAsync(factory, cliente, "F-1"),
            await SeedIssuedAsync(factory, cliente, "F-2"),
            await SeedIssuedAsync(factory, cliente, "F-3"),
        };

        var redirect = await CreatePaymentAsync(client, cliente, invoices, 348m, emit: true);
        var paymentId = PaymentIdFrom(redirect);

        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelling, SatCancellationStatus.InProcess, "En proceso", "Cancelable con aceptación"));
        await PostFormAsync(
            client,
            $"/Pagos/Cancel/{paymentId}",
            $"/Pagos/Detail/{paymentId}",
            new Dictionary<string, string>
            {
                ["reason"] = "02",
                ["replacementUuid"] = string.Empty,
            });

        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithAcceptance, "Cancelado con aceptación", "No cancelable"));
        await PostFormAsync(
            client,
            $"/Pagos/RefreshStatus/{paymentId}",
            $"/Pagos/Detail/{paymentId}",
            []);

        var cancelled = await GetStoredPaymentAsync(factory, paymentId);
        Assert.Equal(PaymentStatus.ComplementCancelled, cancelled.Status);
        Assert.True(cancelled.CanEdit);
        var ledger = new PaymentLedger([cancelled]);
        Assert.All(invoices, invoice => Assert.Equal(invoice.Total, ledger.RemainingBalance(invoice)));

        await PostFormAsync(
            client,
            $"/Pagos/Stamp/{paymentId}",
            $"/Pagos/Detail/{paymentId}",
            []);

        var reissued = await GetStoredPaymentAsync(factory, paymentId);
        Assert.Equal(PaymentStatus.WithComplement, reissued.Status);
        Assert.Equal(2, reissued.Complements.Count);
        Assert.Equal(2, provider.PaymentRequests.Count);
    }

    [Fact]
    public async Task A_payment_without_complement_can_be_edited_and_deleted_but_not_with_a_vigente_one()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        var editableRedirect = await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: false);
        var editableId = PaymentIdFrom(editableRedirect);
        var edit = await client.GetAsync($"/Pagos/Edit/{editableId}");
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Contains("Editar Pago", await HtmlTest.ReadHtmlAsync(edit));

        var delete = await PostFormAsync(client, $"/Pagos/Delete/{editableId}", $"/Pagos/Detail/{editableId}", []);
        Assert.Equal(HttpStatusCode.Redirect, delete.StatusCode);
        Assert.Empty(await ListStoredPaymentsAsync(factory));

        var stampedRedirect = await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: true);
        var stampedId = PaymentIdFrom(stampedRedirect);
        var blockedEdit = await client.GetAsync($"/Pagos/Edit/{stampedId}");
        Assert.Equal(HttpStatusCode.Redirect, blockedEdit.StatusCode);
        Assert.Equal($"/Pagos/Detail/{stampedId}", blockedEdit.Headers.Location!.OriginalString);

        var blockedDelete = await PostFormAsync(client, $"/Pagos/Delete/{stampedId}", $"/Pagos/Detail/{stampedId}", []);
        Assert.Equal(HttpStatusCode.Redirect, blockedDelete.StatusCode);
        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Detail/{stampedId}"));
        Assert.Contains("complemento de pago vigente", detail);
        Assert.Single(await ListStoredPaymentsAsync(factory));
    }

    [Fact]
    public async Task A_payment_without_complement_can_change_its_invoices()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoices = new[]
        {
            await SeedIssuedAsync(factory, cliente, "F-1"),
            await SeedIssuedAsync(factory, cliente, "F-2"),
        };

        var redirect = await CreatePaymentAsync(client, cliente, invoices, 232m, emit: false);
        var paymentId = PaymentIdFrom(redirect);

        var fields = new Dictionary<string, string>
        {
            ["Id"] = paymentId.ToString(CultureInfo.InvariantCulture),
            ["ClienteId"] = cliente.Id.ToString(CultureInfo.InvariantCulture),
            ["PaymentDate"] = "2026-12-13",
            ["FormaPago"] = "03",
            ["Moneda"] = "MXN",
            ["Total"] = "232",
            ["OperationNumber"] = "SPEI-EDITADO",
            ["emit"] = "false",
        };
        for (var i = 0; i < invoices.Length; i++)
        {
            fields[$"Documents[{i}].InvoiceId"] = invoices[i].Id.ToString(CultureInfo.InvariantCulture);
            fields[$"Documents[{i}].Included"] = "true";
            fields[$"Documents[{i}].Partiality"] = "1";
            fields[$"Documents[{i}].PreviousBalance"] = "116";
            fields[$"Documents[{i}].PaidAmount"] = "116";
            fields[$"Documents[{i}].RemainingBalance"] = "0";
            fields[$"Documents[{i}].TaxBase"] = "100";
        }

        var edit = await PostFormAsync(client, $"/Pagos/Edit/{paymentId}", $"/Pagos/Edit/{paymentId}", fields);

        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        var payment = await GetStoredPaymentAsync(factory, paymentId);
        Assert.Equal(2, payment.Documents.Count);
        Assert.Equal("SPEI-EDITADO", payment.OperationNumber);
        Assert.Equal(new DateTime(2026, 12, 13), payment.PaymentDate);
    }

    [Fact]
    public async Task The_complement_can_be_sent_by_email_like_an_invoice()
    {
        var provider = new CapturingPaymentProvider
        {
            Capabilities = new StampProviderCapabilities(CanSendEmail: true, CanQueryStatus: true),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");
        var redirect = await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: true);
        var paymentId = PaymentIdFrom(redirect);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Detail/{paymentId}"));
        Assert.Contains("Enviar por correo a cliente@example.com", detail);

        var sent = await PostFormAsync(
            client,
            $"/Pagos/SendEmail/{paymentId}",
            $"/Pagos/Detail/{paymentId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);

        var email = Assert.Single(provider.SentEmails);
        Assert.Equal("cliente@example.com", email.Email);
        var after = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Detail/{paymentId}"));
        Assert.Contains("se envió por correo", after);
    }

    [Fact]
    public async Task The_ppd_invoice_detail_offers_register_payment_prefilled()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-PPD");

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));
        Assert.Contains("Registrar pago", detail);
        Assert.Contains($"/Pagos/Create?invoiceId={invoice.Id}", detail);
        Assert.Contains("Saldo insoluto", detail);

        var form = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Create?invoiceId={invoice.Id}"));
        Assert.Contains("F-PPD", form);
        Assert.Contains("116.00", form);
    }

    [Fact]
    public async Task A_factura_with_a_vigente_complement_cannot_be_cancelled()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-PPD");

        await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: true);

        var response = await PostFormAsync(
            client,
            $"/Facturas/Cancel/{invoice.Id}",
            $"/Facturas/Issued/{invoice.Id}",
            new Dictionary<string, string>
            {
                ["reason"] = "02",
                ["replacementUuid"] = string.Empty,
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(provider.Cancellations);
        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));
        Assert.Contains("No se puede cancelar la Factura F-PPD", detail);
        Assert.Contains("complemento de pago vigente", detail);
        var stored = await GetStoredInvoiceAsync(factory, invoice.Id);
        Assert.Equal(InvoiceStatus.Vigente, stored.Status);
    }

    [Fact]
    public async Task A_previous_balance_above_the_current_saldo_is_rejected_when_saving()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        var response = await PostFormAsync(
            client,
            "/Pagos/Create",
            "/Pagos/Create",
            new Dictionary<string, string>
            {
                ["ClienteId"] = cliente.Id.ToString(CultureInfo.InvariantCulture),
                ["PaymentDate"] = "2026-12-12",
                ["FormaPago"] = "03",
                ["Moneda"] = "MXN",
                ["Total"] = "116",
                ["OperationNumber"] = "SPEI-0001",
                ["emit"] = "false",
                ["Documents[0].InvoiceId"] = invoice.Id.ToString(CultureInfo.InvariantCulture),
                ["Documents[0].Included"] = "true",
                ["Documents[0].Partiality"] = "1",
                ["Documents[0].PreviousBalance"] = "200",
                ["Documents[0].PaidAmount"] = "116",
                ["Documents[0].RemainingBalance"] = "84",
                ["Documents[0].TaxBase"] = "100",
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "no puede ser mayor que su saldo insoluto vigente",
            await HtmlTest.ReadHtmlAsync(response));
        Assert.Empty(await ListStoredPaymentsAsync(factory));
        Assert.Empty(provider.PaymentRequests);
    }

    [Fact]
    public async Task A_related_document_keeps_the_series_of_its_invoice_when_the_emitter_changes_it()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        using (var scope = factory.Services.CreateScope())
        {
            var emisorRepository = scope.ServiceProvider.GetRequiredService<IEmisorRepository>();
            var emisor = await emisorRepository.GetAsync();
            Assert.NotNull(emisor);
            emisor!.Update(new EmisorData(
                Rfc: "ABC120101AB1",
                LegalName: "Distribuidora del Norte, S.A. de C.V.",
                RegimenFiscal: "601",
                ExpeditionPostalCode: "64000",
                Serie: "G"));
            await emisorRepository.SaveAsync(emisor);
        }

        await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: true);

        var request = Assert.Single(provider.PaymentRequests);
        Assert.Equal("G", request.EmisorSerie);
        var document = Assert.Single(request.Documents);
        Assert.Equal("F", document.InvoiceSeries);
        Assert.Equal("F", (await GetStoredInvoiceAsync(factory, invoice.Id)).Series);
    }

    [Fact]
    public async Task Verifying_without_a_match_explains_why_the_payment_stays_blocked()
    {
        var provider = new CapturingPaymentProvider
        {
            PaymentStampResult = StampResult.Uncertain(PaymentMessages.Uncertain),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");
        var redirect = await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: true);
        var paymentId = PaymentIdFrom(redirect);

        await PostFormAsync(
            client,
            $"/Pagos/Verify/{paymentId}",
            $"/Pagos/Detail/{paymentId}",
            []);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Pagos/Detail/{paymentId}"));
        Assert.Contains(PaymentMessages.VerificationNotFound, detail);
        var stored = await GetStoredPaymentAsync(factory, paymentId);
        Assert.True(stored.IsStampUncertain);
    }

    [Fact]
    public async Task The_history_filter_separates_complements_from_invoices()
    {
        var provider = new CapturingPaymentProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-PPD");
        var redirect = await CreatePaymentAsync(client, cliente, [invoice], 116m, emit: true);
        var paymentId = PaymentIdFrom(redirect);
        var payment = await GetStoredPaymentAsync(factory, paymentId);
        var folio = payment.ActiveComplement!.Folio;

        var complements = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas?tipo=Complements"));
        Assert.Contains("Complemento de pago", complements);
        Assert.Contains(folio, complements);
        Assert.DoesNotContain("F-PPD", complements);

        var invoices = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas?tipo=Invoices"));
        Assert.DoesNotContain(folio, invoices);
        Assert.Contains("F-PPD", invoices);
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

    private static async Task<IssuedInvoice> SeedIssuedAsync(
        WebApplicationFactory<Program> factory,
        Cliente cliente,
        string folio)
    {
        var draft = DraftInvoice.Create(IssuedAt);
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo de acero", 1m, 100m, 0.16m));
        var invoice = IssuedInvoice.Create(
            draft,
            cliente,
            StampResult.Stamped(Guid.NewGuid().ToString(), folio, $"provider-{folio}"),
            IssuedAt,
            series: "F").Value!;

        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIssuedInvoiceRepository>().AddAsync(invoice);
        return invoice;
    }

    private static async Task<HttpResponseMessage> CreatePaymentAsync(
        HttpClient client,
        Cliente cliente,
        IReadOnlyList<IssuedInvoice> invoices,
        decimal total,
        bool emit)
    {
        var fields = new Dictionary<string, string>
        {
            ["ClienteId"] = cliente.Id.ToString(CultureInfo.InvariantCulture),
            ["PaymentDate"] = "2026-12-12",
            ["FormaPago"] = "03",
            ["Moneda"] = "MXN",
            ["Total"] = total.ToString(CultureInfo.InvariantCulture),
            ["OperationNumber"] = "SPEI-0001",
            ["emit"] = emit ? "true" : "false",
        };

        for (var i = 0; i < invoices.Count; i++)
        {
            var invoice = invoices[i];
            fields[$"Documents[{i}].InvoiceId"] = invoice.Id.ToString(CultureInfo.InvariantCulture);
            fields[$"Documents[{i}].Included"] = "true";
            fields[$"Documents[{i}].Partiality"] = "1";
            fields[$"Documents[{i}].PreviousBalance"] = "116";
            fields[$"Documents[{i}].PaidAmount"] = "116";
            fields[$"Documents[{i}].RemainingBalance"] = "0";
            fields[$"Documents[{i}].TaxBase"] = "100";
        }

        var response = await PostFormAsync(
            client,
            "/Pagos/Create",
            "/Pagos/Create",
            fields);

        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Fail($"El alta del Pago no redirigió: {response.StatusCode}\n{body}");
        }

        return response;
    }

    private static int PaymentIdFrom(HttpResponseMessage response)
    {
        var location = response.Headers.Location!.OriginalString;
        return int.Parse(location.Split('/').Last(), CultureInfo.InvariantCulture);
    }

    private static async Task<Payment> GetStoredPaymentAsync(
        WebApplicationFactory<Program> factory,
        int id)
    {
        using var scope = factory.Services.CreateScope();
        var payment = await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().GetAsync(id);
        Assert.NotNull(payment);
        return payment!;
    }

    private static async Task<IReadOnlyList<Payment>> ListStoredPaymentsAsync(
        WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPaymentRepository>().ListAsync();
    }

    private static async Task<IssuedInvoice> GetStoredInvoiceAsync(
        WebApplicationFactory<Program> factory,
        int id)
    {
        using var scope = factory.Services.CreateScope();
        var invoice = await scope.ServiceProvider.GetRequiredService<IIssuedInvoiceRepository>().GetAsync(id);
        Assert.NotNull(invoice);
        return invoice!;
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

    private sealed class CapturingPaymentProvider : IStampProvider
    {
        private int _stamped;
        private readonly List<(string ProviderInvoiceId, string ReasonCode, string? ReplacementUuid)> _cancellations = [];

        public StampProviderCapabilities Capabilities { get; set; } =
            new(CanSendEmail: false, CanQueryStatus: true);

        public List<PaymentStampRequest> PaymentRequests { get; } = [];

        public StampResult? PaymentStampResult { get; set; }

        public List<(string ProviderInvoiceId, string ReasonCode, string? ReplacementUuid)> Cancellations =>
            _cancellations;

        public List<(string ProviderInvoiceId, string Email)> SentEmails { get; } = [];

        public Result<InvoiceStatusSnapshot> StatusResult { get; set; } =
            Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                SatInvoiceStatus.Vigente,
                SatCancellationStatus.None,
                null,
                "Cancelable sin aceptación"));

        public CancellationProviderResult CancelResult { get; set; } =
            CancellationProviderResult.Requested("ACUSE-COMPLEMENTO", "Recibida.");

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<StampResult> StampPaymentAsync(
            PaymentStampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            PaymentRequests.Add(request);
            if (PaymentStampResult is not null)
            {
                return Task.FromResult(PaymentStampResult);
            }

            var folio = $"CP-{Interlocked.Increment(ref _stamped)}";
            return Task.FromResult(StampResult.Stamped(Guid.NewGuid().ToString(), folio, $"provider-{folio}"));
        }

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampResult?>.Success(null));

        public Task<Result<StampFile>> DownloadXmlAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampFile>.Success(new StampFile(
                System.Text.Encoding.UTF8.GetBytes("<cfdi:Comprobante />"),
                $"{providerInvoiceId}.xml",
                "application/xml")));

        public Task<Result<StampFile>> DownloadPdfAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampFile>.Success(new StampFile(
                System.Text.Encoding.ASCII.GetBytes("%PDF-1.4"),
                $"{providerInvoiceId}.pdf",
                "application/pdf")));

        public Task<Result> SendEmailAsync(
            string providerInvoiceId,
            string email,
            CancellationToken cancellationToken = default)
        {
            SentEmails.Add((providerInvoiceId, email));
            return Task.FromResult(Result.Success());
        }

        public Task<CancellationProviderResult> CancelAsync(
            string providerInvoiceId,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default)
        {
            _cancellations.Add((providerInvoiceId, reasonCode, replacementUuid));
            return Task.FromResult(CancelResult);
        }

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(StatusResult);
    }
}
