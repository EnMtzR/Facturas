using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Cobranza;

public class PaymentStamperTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 10, 0, 0);

    [Fact]
    public async Task Stamp_persists_the_attempt_and_registers_the_complement()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenStamped("UUID-1", "CP-1", "provider-1");

        var outcome = await scenario.Stamper.StampAsync(
            scenario.Payment,
            scenario.Cliente,
            scenario.Emisor,
            Now);

        Assert.Equal(PaymentStampOutcomeStatus.Stamped, outcome.Status);
        Assert.NotNull(scenario.Payment.ActiveComplement);
        Assert.Equal("UUID-1", scenario.Payment.ActiveComplement!.Uuid);
        Assert.Equal(PaymentStatus.WithComplement, scenario.Payment.Status);

        var call = Assert.Single(scenario.Provider.Calls);
        Assert.Equal(scenario.Emisor.Serie, call.Request.EmisorSerie);
        Assert.Equal(scenario.Cliente.Rfc, call.Request.ReceptorRfc);
        Assert.Equal("MXN", call.Request.CurrencyCode);
        Assert.Equal(116m, call.Request.Total);
        Assert.Equal(FormaPagoCatalog.Transferencia, call.Request.FormaPago);

        var document = Assert.Single(call.Request.Documents);
        Assert.Equal(scenario.Invoice.Uuid, document.InvoiceUuid);
        Assert.Equal("F", document.InvoiceSeries);
        Assert.Equal(scenario.Invoice.Folio, document.InvoiceFolio);
        Assert.Equal(1, document.Partiality);
        Assert.Equal(116m, document.PreviousBalance);
        Assert.Equal(116m, document.PaidAmount);
        Assert.Equal(0m, document.RemainingBalance);
        Assert.Equal(100m, document.TaxBase);
        Assert.Equal(0.16m, document.TaxRate);

        var attempt = Assert.Single(scenario.Attempts.All);
        Assert.Equal(scenario.Payment.Id, attempt.PaymentId);
        Assert.Equal(StampAttemptStatus.Stamped, attempt.Status);
    }

    [Fact]
    public async Task An_uncertain_result_retries_with_the_same_key_and_locks_the_payment()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();

        var outcome = await scenario.Stamper.StampAsync(
            scenario.Payment,
            scenario.Cliente,
            scenario.Emisor,
            Now);

        Assert.Equal(PaymentStampOutcomeStatus.Uncertain, outcome.Status);
        Assert.True(scenario.Payment.IsStampUncertain);
        Assert.False(scenario.Payment.CanEdit);

        var attempt = Assert.Single(scenario.Attempts.All);
        Assert.Equal(StampAttemptStatus.Uncertain, attempt.Status);
        Assert.Equal(2, scenario.Provider.Calls.Count);
        Assert.All(scenario.Provider.Calls, call => Assert.Equal(attempt.IdempotencyKey, call.Key));
    }

    [Fact]
    public async Task Verify_uses_the_original_key_and_resolves_the_complement_from_the_lookup()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();
        await scenario.Stamper.StampAsync(scenario.Payment, scenario.Cliente, scenario.Emisor, Now);
        var originalKey = Assert.Single(scenario.Attempts.All).IdempotencyKey;

        scenario.Provider.ThenUncertain();
        scenario.Provider.LookupFinds(StampResult.Stamped("UUID-LOOKUP", "CP-LOOKUP", "provider-lookup"));

        var outcome = await scenario.Stamper.VerifyAsync(scenario.Payment, Now);

        Assert.Equal(PaymentStampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-LOOKUP", scenario.Payment.ActiveComplement!.Uuid);
        Assert.Equal(3, scenario.Provider.Calls.Count);
        Assert.All(scenario.Provider.Calls, call => Assert.Equal(originalKey, call.Key));
        Assert.Single(scenario.Provider.Lookups);
    }

    [Fact]
    public async Task A_rejection_unlocks_the_payment_and_keeps_it_editable()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenRejected("Receptor.CfdiUseCode no es válido.");

        var outcome = await scenario.Stamper.StampAsync(
            scenario.Payment,
            scenario.Cliente,
            scenario.Emisor,
            Now);

        Assert.Equal(PaymentStampOutcomeStatus.Rejected, outcome.Status);
        Assert.False(scenario.Payment.IsStampUncertain);
        Assert.True(scenario.Payment.CanEdit);
        Assert.Null(scenario.Payment.ActiveComplement);
        Assert.Equal(StampAttemptStatus.Rejected, Assert.Single(scenario.Attempts.All).Status);
    }

    private sealed class Scenario
    {
        public Scenario()
        {
            Cliente = Cliente.Create(new ClienteData(
                Rfc: "XAXX010101000",
                LegalName: "Comercializadora del Valle, S.A. de C.V.",
                PostalCode: "64000",
                RegimenFiscal: "601",
                UsoCfdi: "G03",
                Email: "cliente@example.com")).Value!;
            Emisor = Emisor.Create(new EmisorData(
                Rfc: "ABC120101AB1",
                LegalName: "Distribuidora del Norte, S.A. de C.V.",
                RegimenFiscal: "601",
                ExpeditionPostalCode: "64000",
                Serie: "F")).Value!;

            var draft = DraftInvoice.Create(Now);
            draft.SetCliente(Cliente.Id, Cliente.UsoCfdi);
            draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
            draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
            Invoice = IssuedInvoice.Create(
                draft,
                Cliente,
                StampResult.Stamped(Guid.NewGuid().ToString(), "F-1", "provider-f1"),
                Now).Value!;

            Payment = Payment.Create(
                Cliente,
                Now,
                FormaPagoCatalog.Transferencia,
                MonedaCatalog.Mxn,
                116m,
                "OP-1",
                Now).Value!;
            Payment.AddDocument(Invoice, "F", 1, 116m, 116m, 0m, 100m);
            Payment.AssignId(1);

            Stamper = new PaymentStamper(Provider, Attempts, Repositories);
        }

        public Cliente Cliente { get; }

        public Emisor Emisor { get; }

        public IssuedInvoice Invoice { get; }

        public Payment Payment { get; }

        public ScriptedPaymentProvider Provider { get; } = new();

        public InMemoryAttemptRepository Attempts { get; } = new();

        public InMemoryPaymentRepository Repositories { get; } = new();

        public PaymentStamper Stamper { get; }
    }

    private sealed class ScriptedPaymentProvider : IStampProvider
    {
        private readonly Queue<Func<PaymentStampRequest, Guid, StampResult>> _steps = new();

        public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

        public List<(Guid Key, PaymentStampRequest Request)> Calls { get; } = [];

        public List<PaymentLookupCriteria> Lookups { get; } = [];

        public Result<StampResult?> LookupResult { get; private set; } =
            Result<StampResult?>.Success(null);

        public ScriptedPaymentProvider ThenStamped(string uuid, string folio, string providerInvoiceId)
        {
            _steps.Enqueue((_, _) => StampResult.Stamped(uuid, folio, providerInvoiceId));
            return this;
        }

        public ScriptedPaymentProvider ThenUncertain()
        {
            _steps.Enqueue((_, _) => StampResult.Uncertain(PaymentMessages.Uncertain));
            return this;
        }

        public ScriptedPaymentProvider ThenRejected(string message)
        {
            _steps.Enqueue((_, _) => StampResult.Rejected(message));
            return this;
        }

        public void LookupFinds(StampResult result) =>
            LookupResult = Result<StampResult?>.Success(result);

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
            Calls.Add((idempotencyKey, request));
            if (_steps.Count == 0)
            {
                return Task.FromResult(StampResult.Uncertain(PaymentMessages.Uncertain));
            }

            return Task.FromResult(_steps.Dequeue()(request, idempotencyKey));
        }

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default)
        {
            Lookups.Add(criteria);
            return Task.FromResult(LookupResult);
        }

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

    private sealed class InMemoryAttemptRepository : IStampAttemptRepository
    {
        public List<StampAttempt> All { get; } = [];

        public Task<StampAttempt?> GetUnresolvedAsync(
            int draftInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt =>
                attempt.DraftInvoiceId == draftInvoiceId && !attempt.IsResolved));

        public Task<StampAttempt?> GetLatestAsync(
            int draftInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt => attempt.DraftInvoiceId == draftInvoiceId));

        public Task<StampAttempt?> GetUnresolvedForPaymentAsync(
            int paymentId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt =>
                attempt.PaymentId == paymentId && !attempt.IsResolved));

        public Task<StampAttempt?> GetLatestForPaymentAsync(
            int paymentId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt => attempt.PaymentId == paymentId));

        public Task AddAsync(StampAttempt attempt, CancellationToken cancellationToken = default)
        {
            All.Add(attempt);
            return Task.CompletedTask;
        }

        public Task SaveAsync(StampAttempt attempt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryPaymentRepository : IPaymentRepository
    {
        private readonly List<Payment> _payments = [];

        public Task<IReadOnlyList<Payment>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Payment>>(_payments.ToList());

        public Task<Payment?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_payments.FirstOrDefault(payment => payment.Id == id));

        public Task<int> AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            payment.AssignId(_payments.Count + 1);
            _payments.Add(payment);
            return Task.FromResult(payment.Id);
        }

        public Task SaveAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            if (!_payments.Contains(payment))
            {
                _payments.Add(payment);
            }

            return Task.CompletedTask;
        }

        public Task DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            _payments.RemoveAll(payment => payment.Id == id);
            return Task.CompletedTask;
        }
    }
}
