using System.Net;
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

public class CancelacionWebTests
{
    private static readonly DateTime IssuedAt = new(2026, 12, 10, 10, 0, 0);
    private static readonly DateTime CancellationAt = new(2026, 12, 11, 9, 0, 0);

    [Fact]
    public async Task The_history_uses_the_cancellation_labels_and_hides_the_action_when_it_no_longer_applies()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var cliente = await SeedEmisorAndClienteAsync(factory);

        var vigente = await SeedIssuedAsync(factory, cliente, "F-VIGENTE");
        await SeedIssuedAsync(factory, cliente, "F-TRAMITE", invoice =>
            invoice.MarkCancellationRequested("02", null, CancellationAt, "ACUSE", CancellationMessages.Requested));
        var cancelada = await SeedIssuedAsync(factory, cliente, "F-CANCELADA", invoice =>
            invoice.ApplyStatus(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithAcceptance, "Cancelado con aceptación", "No cancelable"),
                CancellationAt));
        await SeedIssuedAsync(factory, cliente, "F-RECHAZADA", invoice =>
            invoice.MarkCancellationRejected("02", null, CancellationAt, "ACUSE", "SAT 203: rechazada"));

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));

        Assert.Contains("Timbrada", html);
        Assert.Contains("En trámite", html);
        Assert.Contains("Cancelada", html);
        Assert.Contains("Rechazada", html);
        Assert.Contains($"/Facturas/DownloadXml/{cancelada.Id}", html);
        Assert.Contains($"/Facturas/DownloadPdf/{cancelada.Id}", html);
        Assert.Contains($"data-cancel-invoice=\"{vigente.Id}\"", html);
        Assert.DoesNotContain($"data-cancel-invoice=\"{cancelada.Id}\"", html);
    }

    [Fact]
    public async Task The_detail_offers_cancellation_only_for_a_vigente_or_rejected_invoice()
    {
        var provider = new RecordingProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient();
        var cliente = await SeedEmisorAndClienteAsync(factory);

        var vigente = await SeedIssuedAsync(factory, cliente, "F-VIGENTE");
        var cancelada = await SeedIssuedAsync(factory, cliente, "F-CANCELADA", invoice =>
            invoice.ApplyStatus(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithoutAcceptance, "Cancelado sin aceptación", "No cancelable"),
                CancellationAt));
        var enTramite = await SeedIssuedAsync(factory, cliente, "F-TRAMITE", invoice =>
            invoice.MarkCancellationRequested("02", null, CancellationAt, "ACUSE", CancellationMessages.Requested));
        var rechazada = await SeedIssuedAsync(factory, cliente, "F-RECHAZADA", invoice =>
            invoice.MarkCancellationRejected("02", null, CancellationAt, "ACUSE", "SAT 203: rechazada"));

        var vigenteHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{vigente.Id}"));
        var canceladaHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{cancelada.Id}"));

        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Vigente,
                SatCancellationStatus.InProcess,
                "En proceso",
                "Cancelable con aceptación"));
        var enTramiteHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{enTramite.Id}"));

        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Vigente,
                SatCancellationStatus.None,
                null,
                "Cancelable sin aceptación"));
        var rechazadaHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{rechazada.Id}"));

        Assert.Contains($"data-cancel-invoice=\"{vigente.Id}\"", vigenteHtml);
        Assert.Contains("Vigente", vigenteHtml);
        Assert.DoesNotContain($"data-cancel-invoice=\"{cancelada.Id}\"", canceladaHtml);
        Assert.Contains("Cancelada", canceladaHtml);
        Assert.DoesNotContain($"data-cancel-invoice=\"{enTramite.Id}\"", enTramiteHtml);
        Assert.Contains("Cancelación en trámite", enTramiteHtml);
        Assert.Contains($"data-cancel-invoice=\"{rechazada.Id}\"", rechazadaHtml);
        Assert.Contains("Cancelación rechazada", rechazadaHtml);
        Assert.Contains("SAT 203: rechazada", rechazadaHtml);
    }

    [Fact]
    public async Task Cancelling_with_reason_01_requires_a_replacement_uuid_before_calling_the_provider()
    {
        var provider = new RecordingProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        var response = await PostFormAsync(
            client,
            $"/Facturas/Cancel/{invoice.Id}",
            $"/Facturas/Issued/{invoice.Id}",
            new()
            {
                ["reason"] = "01",
                ["replacementUuid"] = "",
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(provider.Cancellations);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));
        Assert.Contains(CancellationMessages.MissingReplacementUuid, detail);

        var stored = await GetStoredAsync(factory, invoice.Id);
        Assert.Equal(InvoiceStatus.Vigente, stored.Status);
    }

    [Fact]
    public async Task A_requested_cancellation_stays_in_progress_until_a_status_query_confirms_it()
    {
        var provider = new RecordingProvider
        {
            CancelResult = CancellationProviderResult.Requested("ACUSE-BASE64", "Recibida."),
            StatusResult = Result<InvoiceStatusSnapshot>.Success(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None, null, "Cancelable sin aceptación")),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        var cancel = await PostFormAsync(
            client,
            $"/Facturas/Cancel/{invoice.Id}",
            $"/Facturas/Issued/{invoice.Id}",
            new()
            {
                ["reason"] = "02",
                ["replacementUuid"] = "",
            });

        Assert.Equal(HttpStatusCode.Redirect, cancel.StatusCode);
        var requested = await GetStoredAsync(factory, invoice.Id);
        Assert.Equal(InvoiceStatus.CancellationInProgress, requested.Status);
        Assert.Equal("ACUSE-BASE64", requested.CancellationAcknowledgement);
        Assert.Equal("02", requested.CancellationReason);

        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelling, SatCancellationStatus.InProcess, "En proceso", "Cancelable con aceptación"));

        var inProgressHtml = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));
        Assert.Contains("Cancelación en trámite", inProgressHtml);
        Assert.Contains("En proceso", inProgressHtml);
        Assert.Contains("Descargar acuse", inProgressHtml);
        Assert.Contains("Consultar estado", inProgressHtml);

        var token = await HtmlTest.TokenAsync(client, $"/Facturas/Issued/{invoice.Id}");
        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithAcceptance, "Cancelado con aceptación", "No cancelable"));

        var refresh = await client.PostAsync(
            $"/Facturas/RefreshStatus/{invoice.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
            }));

        Assert.Equal(HttpStatusCode.Redirect, refresh.StatusCode);
        var cancelled = await GetStoredAsync(factory, invoice.Id);
        Assert.Equal(InvoiceStatus.Cancelled, cancelled.Status);
        Assert.Equal("Cancelado con aceptación", cancelled.CancellationMessage);
        Assert.Equal("No cancelable", cancelled.CancelableStatus);
    }

    [Fact]
    public async Task A_rejected_cancellation_keeps_the_sat_message_and_offers_a_retry()
    {
        const string satMessage = "SAT 203: el folio fiscal no corresponde al emisor de la solicitud.";
        var provider = new RecordingProvider
        {
            CancelResult = CancellationProviderResult.Rejected(satMessage, "ACUSE-RECHAZO"),
            StatusResult = Result<InvoiceStatusSnapshot>.Success(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None, null, "Cancelable sin aceptación")),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        await PostFormAsync(
            client,
            $"/Facturas/Cancel/{invoice.Id}",
            $"/Facturas/Issued/{invoice.Id}",
            new()
            {
                ["reason"] = "02",
                ["replacementUuid"] = "",
            });

        var stored = await GetStoredAsync(factory, invoice.Id);
        Assert.Equal(InvoiceStatus.CancellationRejected, stored.Status);
        Assert.Equal(satMessage, stored.CancellationMessage);
        Assert.Equal("ACUSE-RECHAZO", stored.CancellationAcknowledgement);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));
        Assert.Contains(satMessage, detail);
        Assert.Contains($"data-cancel-invoice=\"{invoice.Id}\"", detail);
    }

    [Fact]
    public async Task Cancelling_from_the_history_returns_to_the_history_and_shows_the_new_state()
    {
        var provider = new RecordingProvider
        {
            CancelResult = CancellationProviderResult.Requested("ACUSE", "Recibida."),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        var response = await PostFormAsync(
            client,
            $"/Facturas/Cancel/{invoice.Id}",
            "/Facturas",
            new()
            {
                ["reason"] = "02",
                ["replacementUuid"] = "",
                ["returnTo"] = "history",
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Facturas", response.Headers.Location!.OriginalString);

        var html = await HtmlTest.ReadHtmlAsync(await client.GetAsync(response.Headers.Location));
        Assert.Contains("En trámite", html);
    }

    [Fact]
    public async Task A_cancelled_invoice_stays_visible_with_its_files_and_without_email_actions()
    {
        await using var factory = new FacturasWebFactory();
        using var client = factory.CreateClient();
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-CANCELADA", current =>
        {
            current.MarkCancellationRequested("02", null, CancellationAt, "ACUSE", CancellationMessages.Requested);
            current.ApplyStatus(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithAcceptance, "Cancelado con aceptación", "No cancelable"),
                CancellationAt);
        });

        var history = await HtmlTest.ReadHtmlAsync(await client.GetAsync("/Facturas"));
        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));

        Assert.Contains("Cancelada", history);
        Assert.Contains($"/Facturas/DownloadXml/{invoice.Id}", history);
        Assert.Contains($"/Facturas/DownloadPdf/{invoice.Id}", history);
        Assert.Contains("Cancelada", detail);
        Assert.Contains("Descargar XML", detail);
        Assert.Contains("Descargar PDF", detail);
        Assert.DoesNotContain("Enviar por correo a", detail);
        Assert.DoesNotContain("Consultar estado", detail);
        Assert.DoesNotContain($"data-cancel-invoice=\"{invoice.Id}\"", detail);
    }

    [Fact]
    public async Task A_replacement_uuid_outside_the_history_is_warned_but_not_blocked()
    {
        var provider = new RecordingProvider();
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");
        var replacement = Guid.NewGuid().ToString();

        var response = await PostFormAsync(
            client,
            $"/Facturas/Cancel/{invoice.Id}",
            $"/Facturas/Issued/{invoice.Id}",
            new()
            {
                ["reason"] = "01",
                ["replacementUuid"] = replacement,
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var call = Assert.Single(provider.Cancellations);
        Assert.Equal(replacement.ToUpperInvariant(), call.ReplacementUuid);

        provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Cancelling,
                SatCancellationStatus.InProcess,
                "En proceso",
                "Cancelable con aceptación"));
        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync(response.Headers.Location));

        Assert.Contains("no está en el Historial", detail);
        Assert.Contains("Cancelación en trámite", detail);
    }

    [Fact]
    public async Task A_cancelled_invoice_cannot_be_sent_by_posting_the_email_endpoint()
    {
        var provider = new RecordingProvider
        {
            Capabilities = new StampProviderCapabilities(CanSendEmail: true, CanQueryStatus: false),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-CANCELADA", current =>
            current.ApplyStatus(
                new InvoiceStatusSnapshot(
                    SatInvoiceStatus.Cancelled,
                    SatCancellationStatus.CancelledWithAcceptance,
                    "Cancelado con aceptación",
                    "No cancelable"),
                CancellationAt));

        var token = await HtmlTest.TokenAsync(client, $"/Facturas/Issued/{invoice.Id}");
        var response = await client.PostAsync(
            $"/Facturas/SendEmail/{invoice.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(provider.SentEmails);

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));
        Assert.Contains(EmailMessages.Cancelled, detail);
    }

    [Fact]
    public async Task The_detail_warns_when_the_automatic_status_query_fails()
    {
        var provider = new RecordingProvider
        {
            StatusResult = Result<InvoiceStatusSnapshot>.Failure(
                [new("Cancelación", "No se pudo consultar el estado de la Factura.")]),
        };
        await using var factory = WithProvider(provider);
        using var client = factory.CreateClient();
        var cliente = await SeedEmisorAndClienteAsync(factory);
        var invoice = await SeedIssuedAsync(factory, cliente, "F-1");

        var detail = await HtmlTest.ReadHtmlAsync(await client.GetAsync($"/Facturas/Issued/{invoice.Id}"));

        Assert.Contains("No se pudo consultar el estado", detail);
    }

    [Fact]
    public async Task The_cancellation_state_and_acknowledgement_survive_reopening_the_application()
    {
        var databasePath = Path.Combine(
            Path.GetTempPath(),
            $"facturas-cancelacion-{Guid.NewGuid():N}.db");
        try
        {
            int invoiceId;
            await using (var firstRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
            {
                var cliente = await SeedEmisorAndClienteAsync(firstRun);
                var invoice = await SeedIssuedAsync(firstRun, cliente, "F-PERSISTE");
                invoiceId = invoice.Id;

                using var scope = firstRun.Services.CreateScope();
                var canceller = scope.ServiceProvider.GetRequiredService<InvoiceCanceller>();
                var outcome = await canceller.CancelAsync(invoice, "02", null, CancellationAt);
                Assert.True(outcome.Requested);
            }

            await using (var secondRun = new FacturasWebFactory(databasePath, deleteDatabaseOnDispose: false))
            {
                var stored = await GetStoredAsync(secondRun, invoiceId);
                Assert.Equal(InvoiceStatus.CancellationInProgress, stored.Status);
                Assert.Equal("02", stored.CancellationReason);
                Assert.Equal(CancellationAt, stored.CancellationRequestedAt);
                Assert.False(string.IsNullOrWhiteSpace(stored.CancellationAcknowledgement));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var path in new[] { databasePath, $"{databasePath}-shm", $"{databasePath}-wal" })
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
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
        string folio,
        Action<IssuedInvoice>? configure = null)
    {
        var draft = DraftInvoice.Create(IssuedAt);
        draft.SetCliente(cliente.Id, cliente.UsoCfdi);
        draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo de acero", 1m, 100m, 0.16m));
        var invoice = IssuedInvoice.Create(
            draft,
            cliente,
            StampResult.Stamped(Guid.NewGuid().ToString(), folio, $"provider-{folio}"),
            IssuedAt,
            providerName: StampProviderNames.Simulated).Value!;
        configure?.Invoke(invoice);

        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIssuedInvoiceRepository>().AddAsync(invoice);
        return invoice;
    }

    private static async Task<IssuedInvoice> GetStoredAsync(
        WebApplicationFactory<Program> factory,
        int id)
    {
        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<IIssuedInvoiceRepository>().GetAsync(id);
        Assert.NotNull(stored);
        return stored!;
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

    private sealed class RecordingProvider : IStampProvider
    {
        public StampProviderCapabilities Capabilities { get; set; } =
            new(CanSendEmail: false, CanQueryStatus: true);

        public CancellationProviderResult CancelResult { get; set; } =
            CancellationProviderResult.Requested("ACUSE", "Recibida.");

        public Result<InvoiceStatusSnapshot> StatusResult { get; set; } =
            Result<InvoiceStatusSnapshot>.Success(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None, null, "Cancelable sin aceptación"));

        public List<(string ProviderInvoiceId, string ReasonCode, string? ReplacementUuid)> Cancellations { get; } = [];

        public List<(string ProviderInvoiceId, string Email)> SentEmails { get; } = [];

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<StampResult> StampPaymentAsync(
            PaymentStampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<StampFile>> DownloadXmlAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<StampFile>> DownloadPdfAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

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
            Cancellations.Add((providerInvoiceId, reasonCode, replacementUuid));
            return Task.FromResult(CancelResult);
        }

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(StatusResult);
    }
}
