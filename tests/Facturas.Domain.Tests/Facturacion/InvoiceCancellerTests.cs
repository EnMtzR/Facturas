using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class InvoiceCancellerTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0);
    private static readonly DateTime IssuedAt = new(2026, 12, 9, 10, 0, 0);

    [Fact]
    public async Task Cancel_sends_the_provider_invoice_id_reason_and_replacement()
    {
        var scenario = new Scenario();

        var outcome = await scenario.CancelAsync("01", "11111111-2222-4333-8444-555555555555");

        Assert.True(outcome.Requested);
        var call = Assert.Single(scenario.Provider.Cancellations);
        Assert.Equal("provider-1", call.ProviderInvoiceId);
        Assert.Equal("01", call.ReasonCode);
        Assert.Equal("11111111-2222-4333-8444-555555555555", call.ReplacementUuid);
    }

    [Fact]
    public async Task Cancel_with_reason_01_without_replacement_is_rejected_before_calling_the_provider()
    {
        var scenario = new Scenario();

        var outcome = await scenario.CancelAsync("01", " ");

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Equal(CancellationMessages.MissingReplacementUuid, outcome.Message);
        Assert.Empty(scenario.Provider.Cancellations);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
    }

    [Fact]
    public async Task Cancel_with_reason_01_with_a_malformed_replacement_is_rejected()
    {
        var scenario = new Scenario();

        var outcome = await scenario.CancelAsync("01", "no-es-un-uuid");

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Equal(CancellationMessages.InvalidReplacementUuid, outcome.Message);
        Assert.Empty(scenario.Provider.Cancellations);
    }

    [Fact]
    public async Task Cancel_ignores_a_replacement_uuid_for_other_reasons()
    {
        var scenario = new Scenario();

        var outcome = await scenario.CancelAsync("02", "11111111-2222-4333-8444-555555555555");

        Assert.True(outcome.Requested);
        Assert.Null(Assert.Single(scenario.Provider.Cancellations).ReplacementUuid);
        Assert.Null(scenario.Invoice.ReplacementUuid);
    }

    [Fact]
    public async Task An_invalid_reason_does_not_change_the_invoice()
    {
        var scenario = new Scenario();

        var outcome = await scenario.CancelAsync("99", null);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Equal(CancellationMessages.InvalidReason, outcome.Message);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
        Assert.Empty(scenario.Provider.Cancellations);
    }

    [Fact]
    public async Task A_200_leaves_the_invoice_in_cancellation_in_progress_with_the_acknowledgement()
    {
        var scenario = new Scenario();
        scenario.Provider.CancelResult = CancellationProviderResult.Requested("ACUSE-BASE64", "Recibida.");

        var outcome = await scenario.CancelAsync("02", null);

        Assert.True(outcome.Requested);
        Assert.Equal(InvoiceStatus.CancellationInProgress, scenario.Invoice.Status);
        Assert.Equal("02", scenario.Invoice.CancellationReason);
        Assert.Null(scenario.Invoice.ReplacementUuid);
        Assert.Equal(Now, scenario.Invoice.CancellationRequestedAt);
        Assert.Equal("ACUSE-BASE64", scenario.Invoice.CancellationAcknowledgement);
        Assert.Equal(CancellationMessages.Requested, scenario.Invoice.CancellationMessage);
        Assert.True(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_422_marks_the_cancellation_rejected_and_keeps_the_sat_message()
    {
        var scenario = new Scenario();
        scenario.Provider.CancelResult = CancellationProviderResult.Rejected(
            "SAT 203: el folio fiscal no corresponde al emisor de la solicitud de cancelación.",
            "ACUSE-RECHAZO");

        var outcome = await scenario.CancelAsync("02", null);

        Assert.True(outcome.Rejected);
        Assert.Equal(InvoiceStatus.CancellationRejected, scenario.Invoice.Status);
        Assert.Contains("SAT 203", scenario.Invoice.CancellationMessage);
        Assert.Equal("ACUSE-RECHAZO", scenario.Invoice.CancellationAcknowledgement);
        Assert.True(scenario.Invoice.CanBeCancelled);
    }

    [Fact]
    public async Task A_rejected_cancellation_can_be_retried()
    {
        var scenario = new Scenario();
        scenario.Provider.CancelResult = CancellationProviderResult.Rejected("SAT 205: espera.");
        await scenario.CancelAsync("02", null);
        scenario.Provider.CancelResult = CancellationProviderResult.Requested("ACUSE-2", "Recibida.");

        var retry = await scenario.CancelAsync("03", null);

        Assert.True(retry.Requested);
        Assert.Equal(InvoiceStatus.CancellationInProgress, scenario.Invoice.Status);
        Assert.Equal("03", scenario.Invoice.CancellationReason);
        Assert.Equal("ACUSE-2", scenario.Invoice.CancellationAcknowledgement);
        Assert.Equal(2, scenario.Provider.Cancellations.Count);
    }

    [Fact]
    public async Task A_failed_request_does_not_change_the_state()
    {
        var scenario = new Scenario();
        scenario.Provider.CancelResult = CancellationProviderResult.Failed("No hubo respuesta.");

        var outcome = await scenario.CancelAsync("02", null);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Equal("No hubo respuesta.", outcome.Message);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
        Assert.Null(scenario.Invoice.CancellationAcknowledgement);
        Assert.False(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_cancelled_invoice_cannot_be_cancelled_again()
    {
        var scenario = new Scenario();
        scenario.Invoice.ApplyStatus(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithAcceptance, "Cancelado con aceptación", "No cancelable"),
            Now);

        var outcome = await scenario.CancelAsync("02", null);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Equal(CancellationMessages.AlreadyCancelled, outcome.Message);
        Assert.Empty(scenario.Provider.Cancellations);
    }

    [Fact]
    public async Task An_invoice_in_progress_cannot_be_cancelled_again()
    {
        var scenario = new Scenario();
        scenario.Invoice.MarkCancellationRequested("02", null, Now, "ACUSE", CancellationMessages.Requested);

        var outcome = await scenario.CancelAsync("02", null);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Equal(CancellationMessages.AlreadyInProgress, outcome.Message);
        Assert.Empty(scenario.Provider.Cancellations);
    }

    [Fact]
    public async Task A_status_query_is_the_only_way_to_cancelled()
    {
        var scenario = new Scenario();
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Cancelled, SatCancellationStatus.CancelledWithAcceptance, "Cancelado con aceptación", "No cancelable"));

        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);

        var outcome = await scenario.RefreshStatusAsync();

        Assert.True(outcome.Succeeded);
        Assert.Equal(InvoiceStatus.Cancelled, scenario.Invoice.Status);
        Assert.Equal("Cancelado con aceptación", scenario.Invoice.CancellationMessage);
        Assert.Equal("No cancelable", scenario.Invoice.CancelableStatus);
        Assert.Equal(Now, scenario.Invoice.StatusCheckedAt);
        Assert.True(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_status_query_with_a_rejection_keeps_the_sat_status_and_allows_retry()
    {
        var scenario = new Scenario();
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.Rejected, "Solicitud rechazada", "Cancelable con aceptación"));

        var outcome = await scenario.RefreshStatusAsync();

        Assert.True(outcome.Succeeded);
        Assert.Equal(InvoiceStatus.CancellationRejected, scenario.Invoice.Status);
        Assert.Equal("Solicitud rechazada", scenario.Invoice.CancellationMessage);
        Assert.True(scenario.Invoice.CanBeCancelled);
    }

    [Fact]
    public async Task A_status_query_without_a_request_does_not_erase_a_previous_rejection_message()
    {
        var scenario = new Scenario();
        scenario.Invoice.MarkCancellationRejected("02", null, Now, "ACUSE", "SAT 203: rechazada");
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None, null, "Cancelable sin aceptación"));

        await scenario.RefreshStatusAsync();

        Assert.Equal(InvoiceStatus.CancellationRejected, scenario.Invoice.Status);
        Assert.Equal("SAT 203: rechazada", scenario.Invoice.CancellationMessage);
        Assert.Equal("Cancelable sin aceptación", scenario.Invoice.CancelableStatus);
    }

    [Fact]
    public async Task A_status_rejection_does_not_overwrite_the_detailed_sat_message()
    {
        var scenario = new Scenario();
        scenario.Invoice.MarkCancellationRejected("02", null, Now, "ACUSE", "SAT 203: detalle del rechazo");
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Vigente,
                SatCancellationStatus.Rejected,
                "Solicitud rechazada",
                "Cancelable con aceptación"));

        await scenario.RefreshStatusAsync();

        Assert.Equal(InvoiceStatus.CancellationRejected, scenario.Invoice.Status);
        Assert.Equal("SAT 203: detalle del rechazo", scenario.Invoice.CancellationMessage);
    }

    [Fact]
    public async Task A_status_without_a_request_returns_an_in_progress_invoice_to_vigente()
    {
        var scenario = new Scenario();
        scenario.Invoice.MarkCancellationRequested("02", null, Now, "ACUSE", CancellationMessages.Requested);
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Vigente,
                SatCancellationStatus.None,
                null,
                "Cancelable sin aceptación"));

        var outcome = await scenario.RefreshStatusAsync();

        Assert.True(outcome.Succeeded);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
        Assert.True(scenario.Invoice.CanBeCancelled);
        Assert.Equal(CancellationMessages.NotRequested, scenario.Invoice.CancellationMessage);
    }

    [Fact]
    public async Task A_status_query_in_process_keeps_the_invoice_in_progress()
    {
        var scenario = new Scenario();
        scenario.Invoice.MarkCancellationRequested("02", null, Now, "ACUSE", CancellationMessages.Requested);
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.InProcess, "En proceso", "Cancelable con aceptación"));

        await scenario.RefreshStatusAsync();

        Assert.Equal(InvoiceStatus.CancellationInProgress, scenario.Invoice.Status);
        Assert.Equal("En proceso", scenario.Invoice.CancellationMessage);
    }

    [Fact]
    public async Task A_status_not_found_keeps_the_state_and_explains_it()
    {
        var scenario = new Scenario();
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Success(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.NotFound,
                SatCancellationStatus.None,
                null,
                null,
                "El SAT no encontró la Factura. Una Factura recién timbrada puede tardar en aparecer."));

        var outcome = await scenario.RefreshStatusAsync();

        Assert.True(outcome.Succeeded);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
        Assert.Null(scenario.Invoice.CancellationMessage);
    }

    [Fact]
    public async Task A_provider_without_status_capability_does_not_query()
    {
        var scenario = new Scenario();
        scenario.Provider.Capabilities = new StampProviderCapabilities(CanSendEmail: false, CanQueryStatus: false);

        var outcome = await scenario.RefreshStatusAsync();

        Assert.False(outcome.Succeeded);
        Assert.Equal(CancellationMessages.ProviderCannotQueryStatus, outcome.Message);
        Assert.Equal(0, scenario.Provider.StatusCalls);
    }

    [Fact]
    public async Task A_status_failure_is_explained_without_changing_the_state()
    {
        var scenario = new Scenario();
        scenario.Provider.StatusResult = Result<InvoiceStatusSnapshot>.Failure(
            [new("Cancelación", "No se pudo consultar el estado.")]);

        var outcome = await scenario.RefreshStatusAsync();

        Assert.False(outcome.Succeeded);
        Assert.Contains("No se pudo consultar el estado.", outcome.Message);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
    }

    [Fact]
    public async Task A_transport_failure_while_cancelling_does_not_change_the_state()
    {
        var scenario = new Scenario();
        scenario.Provider.CancelException = new HttpRequestException("La conexión se cortó.");

        var outcome = await scenario.CancelAsync("02", null);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Contains("no hubo respuesta", outcome.Message);
        Assert.Equal(InvoiceStatus.Vigente, scenario.Invoice.Status);
    }

    [Fact]
    public async Task A_factura_with_a_payment_cannot_be_cancelled_and_the_message_says_what_is_missing()
    {
        var scenario = new Scenario();
        var cliente = Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;
        var payment = Payment.Create(
            cliente,
            Now,
            FormaPagoCatalog.Transferencia,
            MonedaCatalog.Mxn,
            116m,
            "OP-1",
            Now).Value!;
        payment.AddDocument(scenario.Invoice, "F", 1, 116m, 116m, 0m, 100m);
        payment.MarkComplementStamped("UUID-CP", "CP-1", "provider-cp", Now);

        var canceller = new InvoiceCanceller(
            scenario.Provider,
            scenario.Repository,
            new StubPaymentsRepository([payment]));

        var outcome = await canceller.CancelAsync(scenario.Invoice, "02", null, Now);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Contains("complemento de pago vigente", outcome.Message);
        Assert.Empty(scenario.Provider.Cancellations);
    }

    [Fact]
    public async Task A_factura_with_a_payment_whose_complement_was_cancelled_still_cannot_be_cancelled()
    {
        var scenario = new Scenario();
        var cliente = Cliente.Create(new ClienteData(
            Rfc: "XAXX010101000",
            LegalName: "Comercializadora del Valle, S.A. de C.V.",
            PostalCode: "64000",
            RegimenFiscal: "601",
            UsoCfdi: "G03",
            Email: "cliente@example.com")).Value!;
        var payment = Payment.Create(
            cliente,
            Now,
            FormaPagoCatalog.Transferencia,
            MonedaCatalog.Mxn,
            116m,
            "OP-1",
            Now).Value!;
        payment.AddDocument(scenario.Invoice, "F", 1, 116m, 116m, 0m, 100m);
        payment.MarkComplementStamped("UUID-CP", "CP-1", "provider-cp", Now);
        payment.ApplyComplementStatus(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Cancelled,
                SatCancellationStatus.CancelledWithAcceptance,
                "Cancelado con aceptación",
                "No cancelable"),
            Now);

        var canceller = new InvoiceCanceller(
            scenario.Provider,
            scenario.Repository,
            new StubPaymentsRepository([payment]));

        var outcome = await canceller.CancelAsync(scenario.Invoice, "02", null, Now);

        Assert.Equal(CancellationOutcomeStatus.NotSent, outcome.Status);
        Assert.Contains("Pago(s) registrado(s)", outcome.Message);
        Assert.Empty(scenario.Provider.Cancellations);
    }

    private sealed class Scenario
    {
        public Scenario()
        {
            var draft = DraftInvoice.Create(IssuedAt);
            draft.SetCliente(0, "G03");
            draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
            draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
            Invoice = IssuedInvoice.Create(
                draft,
                Cliente.Create(new ClienteData(
                    Rfc: "XAXX010101000",
                    LegalName: "Comercializadora del Valle, S.A. de C.V.",
                    PostalCode: "64000",
                    RegimenFiscal: "601",
                    UsoCfdi: "G03",
                    Email: "cliente@example.com")).Value!,
                StampResult.Stamped("UUID-1", "F-1", "provider-1"),
                IssuedAt).Value!;
            Canceller = new InvoiceCanceller(Provider, Repository, new NoPaymentsRepository());
        }

        public IssuedInvoice Invoice { get; }

        public FakeStampProvider Provider { get; } = new();

        public InMemoryIssuedInvoiceRepository Repository { get; } = new();

        public InvoiceCanceller Canceller { get; }

        public Task<CancellationOutcome> CancelAsync(string? reason, string? replacementUuid) =>
            Canceller.CancelAsync(Invoice, reason, replacementUuid, Now);

        public Task<StatusRefreshOutcome> RefreshStatusAsync() =>
            Canceller.RefreshStatusAsync(Invoice, Now);
    }

    private sealed class FakeStampProvider : IStampProvider
    {
        public StampProviderCapabilities Capabilities { get; set; } = new(CanSendEmail: false, CanQueryStatus: true);

        public CancellationProviderResult CancelResult { get; set; } =
            CancellationProviderResult.Requested("ACUSE", "Recibida.");

        public Result<InvoiceStatusSnapshot> StatusResult { get; set; } =
            Result<InvoiceStatusSnapshot>.Success(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None, null, "Cancelable sin aceptación"));

        public Exception? CancelException { get; set; }

        public List<(string ProviderInvoiceId, string ReasonCode, string? ReplacementUuid)> Cancellations { get; } = [];

        public int StatusCalls { get; private set; }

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
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CancellationProviderResult> CancelAsync(
            string providerInvoiceId,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default)
        {
            if (CancelException is not null)
            {
                throw CancelException;
            }

            Cancellations.Add((providerInvoiceId, reasonCode, replacementUuid));
            return Task.FromResult(CancelResult);
        }

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default)
        {
            StatusCalls++;
            return Task.FromResult(StatusResult);
        }
    }

    private sealed class InMemoryIssuedInvoiceRepository : IIssuedInvoiceRepository
    {
        public bool Saved { get; private set; }

        public Task<IReadOnlyList<IssuedInvoice>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IssuedInvoice>>([]);

        public Task<IssuedInvoice?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<IssuedInvoice?>(null);

        public Task<IssuedInvoice?> GetByUuidAsync(string uuid, CancellationToken cancellationToken = default) =>
            Task.FromResult<IssuedInvoice?>(null);

        public Task AddAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }

    private sealed class StubPaymentsRepository(IReadOnlyList<Payment> payments) : IPaymentRepository
    {
        public Task<IReadOnlyList<Payment>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(payments);

        public Task<Payment?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(payments.FirstOrDefault(payment => payment.Id == id));

        public Task<int> AddAsync(Payment payment, CancellationToken cancellationToken = default) =>
            Task.FromResult(payment.Id);

        public Task SaveAsync(Payment payment, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(int id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
