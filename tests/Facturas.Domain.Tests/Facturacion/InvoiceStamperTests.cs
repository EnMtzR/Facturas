using System.Text.Json;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class InvoiceStamperTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0);
    private static readonly DateTime CreatedAt = new(2026, 12, 7, 11, 0, 0);

    [Fact]
    public async Task A_timeout_is_retried_with_the_same_key_and_body_and_recovers_the_stamp()
    {
        var scenario = new Scenario();
        scenario.Provider
            .ThenTimeout()
            .ThenStamped("UUID-1", "F-1", "provider-1");
        StampAttempt? persistedWhenCalled = null;
        scenario.Provider.OnStamp = () => persistedWhenCalled ??= scenario.Attempts.UnresolvedFor(Scenario.DraftId);

        var outcome = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-1", outcome.Invoice!.Uuid);
        Assert.Equal("F", outcome.Invoice.Series);
        Assert.Equal(2, scenario.Provider.Calls.Count);
        Assert.Equal(scenario.Provider.Calls[0].Key, scenario.Provider.Calls[1].Key);
        Assert.Equal(scenario.Provider.Calls[0].Request.ReceptorRfc, scenario.Provider.Calls[1].Request.ReceptorRfc);
        Assert.Equal(scenario.Provider.Calls[0].Request.Total, scenario.Provider.Calls[1].Request.Total);
        Assert.Equal(scenario.Provider.Calls[0].Request.Concepts.Count, scenario.Provider.Calls[1].Request.Concepts.Count);
        Assert.NotNull(persistedWhenCalled);
        Assert.Equal(scenario.Provider.Calls[0].Key, persistedWhenCalled!.IdempotencyKey);
        Assert.Equal(StampAttemptStatus.Stamped, persistedWhenCalled.Status);
        Assert.False(scenario.Draft.IsStampUncertain);
        Assert.True(scenario.Drafts.Deleted);
        Assert.Single(scenario.Issued.Invoices);
    }

    [Fact]
    public async Task A_persistent_500_leaves_the_draft_uncertain_and_locked()
    {
        var scenario = new Scenario();
        scenario.Provider
            .ThenUncertain()
            .ThenUncertain();

        var outcome = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Uncertain, outcome.Status);
        Assert.Contains("pudo haberse timbrado", outcome.Message);
        Assert.Contains("Verificar resultado", outcome.Message);
        Assert.True(scenario.Draft.IsStampUncertain);
        Assert.False(scenario.Drafts.Deleted);
        Assert.Empty(scenario.Issued.Invoices);

        var attempt = Assert.Single(scenario.Attempts.All);
        Assert.Equal(StampAttemptStatus.Uncertain, attempt.Status);
        Assert.Equal(2, scenario.Provider.Calls.Count);
        Assert.Equal(scenario.Provider.Calls[0].Key, scenario.Provider.Calls[1].Key);
    }

    [Fact]
    public async Task An_uncertain_draft_cannot_be_stamped_again_and_never_gets_a_new_key()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();
        await scenario.StampAsync();
        var originalKey = scenario.Provider.Calls[0].Key;

        var outcome = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Blocked, outcome.Status);
        Assert.Equal(StampMessages.Locked, outcome.Message);
        Assert.Equal(2, scenario.Provider.Calls.Count);
        Assert.All(scenario.Provider.Calls, call => Assert.Equal(originalKey, call.Key));
    }

    [Fact]
    public async Task Verification_retries_with_the_original_key_and_recovers_the_stamp()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();
        await scenario.StampAsync();
        var originalKey = scenario.Provider.Calls[0].Key;
        scenario.Provider.ThenStamped("UUID-9", "F-9", "provider-9");

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-9", outcome.Invoice!.Uuid);
        Assert.Equal(3, scenario.Provider.Calls.Count);
        Assert.All(scenario.Provider.Calls, call => Assert.Equal(originalKey, call.Key));
        Assert.False(scenario.Draft.IsStampUncertain);
        Assert.True(scenario.Drafts.Deleted);
        Assert.Single(scenario.Issued.Invoices);
    }

    [Fact]
    public async Task Verification_falls_back_to_a_lookup_by_recipient_and_dates_when_the_key_expired()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();
        await scenario.StampAsync();
        var originalKey = scenario.Provider.Calls[0].Key;
        scenario.Provider
            .ThenUncertain()
            .FoundWhenLookingUp(StampResult.Stamped("UUID-FOUND", "F-FOUND", "provider-found"));

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-FOUND", outcome.Invoice!.Uuid);
        Assert.Equal(StampMessages.ResolvedFromLookup, outcome.Message);
        Assert.Equal(3, scenario.Provider.Calls.Count);
        Assert.All(scenario.Provider.Calls, call => Assert.Equal(originalKey, call.Key));
        var lookup = Assert.Single(scenario.Provider.Lookups);
        Assert.Equal("XAXX010101000", lookup.ReceptorRfc);
        Assert.Equal(116m, lookup.Total);
        Assert.True(lookup.From < lookup.To);
        Assert.False(scenario.Draft.IsStampUncertain);
    }

    [Fact]
    public async Task Verification_that_cannot_find_the_invoice_keeps_the_draft_uncertain()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();
        await scenario.StampAsync();
        scenario.Provider.ThenUncertain().FoundNothingWhenLookingUp();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Uncertain, outcome.Status);
        Assert.Equal(StampMessages.VerificationNotFound, outcome.Message);
        Assert.True(scenario.Draft.IsStampUncertain);
        Assert.Empty(scenario.Issued.Invoices);
    }

    [Fact]
    public async Task A_rejection_does_not_lock_the_draft_and_the_next_deliberate_attempt_uses_a_new_key()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenRejected("Receptor.TaxRegimeCode: no corresponde.");
        var rejected = await scenario.StampAsync();
        var rejectedKey = scenario.Provider.Calls[0].Key;

        Assert.Equal(StampOutcomeStatus.Rejected, rejected.Status);
        Assert.Contains("no corresponde", rejected.Message);
        Assert.False(scenario.Draft.IsStampUncertain);
        Assert.Equal(StampAttemptStatus.Rejected, Assert.Single(scenario.Attempts.All).Status);

        scenario.Provider.ThenStamped("UUID-2", "F-2", "provider-2");
        var stamped = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, stamped.Status);
        Assert.NotEqual(rejectedKey, scenario.Provider.Calls[^1].Key);
    }

    [Fact]
    public async Task Verifying_a_draft_without_an_unresolved_attempt_explains_there_is_nothing_to_verify()
    {
        var scenario = new Scenario();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Blocked, outcome.Status);
        Assert.Equal(StampMessages.NothingToVerify, outcome.Message);
        Assert.Empty(scenario.Provider.Calls);
    }

    [Fact]
    public async Task Resolving_a_stamp_that_was_already_registered_does_not_duplicate_the_invoice()
    {
        var scenario = new Scenario();
        var alreadyIssued = IssuedInvoice.Create(
            scenario.Draft,
            scenario.Cliente,
            StampResult.Stamped("UUID-1", "F-1", "provider-1"),
            Now).Value!;
        scenario.Issued.Invoices.Add(alreadyIssued);
        scenario.Provider.ThenStamped("UUID-1", "F-1", "provider-1");

        var outcome = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Same(alreadyIssued, outcome.Invoice);
        Assert.Single(scenario.Issued.Invoices);
        Assert.True(scenario.Drafts.Deleted);
    }

    [Fact]
    public async Task A_successful_stamp_is_persisted_as_a_resolved_attempt()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenStamped("UUID-1", "F-1", "provider-1");

        await scenario.StampAsync();

        var attempt = Assert.Single(scenario.Attempts.All);
        Assert.True(attempt.IsResolved);
        Assert.Equal(StampAttemptStatus.Stamped, attempt.Status);
        Assert.Equal("UUID-1", attempt.Uuid);
        Assert.Equal("F-1", attempt.Folio);
    }

    [Fact]
    public async Task Verification_recovers_a_stamped_attempt_left_behind_by_a_restart()
    {
        var scenario = new Scenario();
        scenario.Attempts.All.Add(scenario.ResolvedAttempt(StampAttemptStatus.Stamped));
        scenario.Draft.MarkStampUncertain();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-LEFT", outcome.Invoice!.Uuid);
        Assert.Empty(scenario.Provider.Calls);
        Assert.False(scenario.Draft.IsStampUncertain);
        Assert.True(scenario.Drafts.Deleted);
    }

    [Fact]
    public async Task Verification_recovers_a_rejected_attempt_left_behind_by_a_restart()
    {
        var scenario = new Scenario();
        scenario.Attempts.All.Add(scenario.ResolvedAttempt(StampAttemptStatus.Rejected));
        scenario.Draft.MarkStampUncertain();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Rejected, outcome.Status);
        Assert.Equal(StampMessages.PreviousRejectionRecovered, outcome.Message);
        Assert.False(scenario.Draft.IsStampUncertain);
        Assert.Empty(scenario.Provider.Calls);
    }

    [Fact]
    public async Task Verification_keeps_the_draft_locked_when_the_lookup_is_ambiguous()
    {
        var scenario = new Scenario();
        scenario.Provider.ThenUncertain().ThenUncertain();
        await scenario.StampAsync();
        scenario.Provider
            .ThenUncertain()
            .LookupFails("Se encontraron varias facturas con los mismos datos.");

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Uncertain, outcome.Status);
        Assert.Equal("Se encontraron varias facturas con los mismos datos.", outcome.Message);
        Assert.True(scenario.Draft.IsStampUncertain);
        Assert.Empty(scenario.Issued.Invoices);
    }

    [Fact]
    public async Task Verification_seeds_the_cfdi_use_of_an_old_draft_from_the_persisted_attempt()
    {
        var scenario = new Scenario();
        var oldDraft = DraftInvoice.Restore(
            Scenario.DraftId,
            clienteId: 7,
            CreatedAt,
            DraftOrigin.Manual,
            factorValue: null,
            isFactorApplied: false,
            isStampUncertain: false,
            concepts: []);
        oldDraft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
        oldDraft.MarkStampUncertain();
        scenario.UseDraft(oldDraft);
        scenario.Attempts.All.Add(StampAttempt.Start(
            Scenario.DraftId,
            Guid.NewGuid(),
            Scenario.OldRequestBody(),
            Now));
        scenario.Provider.ThenStamped("UUID-OLD", "F-OLD", "provider-old");

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("G03", outcome.Invoice!.UsoCfdi);
        Assert.True(scenario.Drafts.Deleted);
    }

    private sealed class Scenario
    {
        public const int DraftId = 1;

        public Scenario()
        {
            Draft = DraftInvoice.Restore(
                DraftId,
                clienteId: 7,
                CreatedAt,
                DraftOrigin.Manual,
                factorValue: null,
                isFactorApplied: false,
                isStampUncertain: false,
                concepts: [],
                usoCfdi: "G03");
            Draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
            Cliente = Cliente.Create(new ClienteData(
                Rfc: "XAXX010101000",
                LegalName: "Comercializadora del Valle, S.A. de C.V.",
                PostalCode: "64000",
                RegimenFiscal: "601",
                UsoCfdi: "G03",
                Email: "cliente@example.com")).Value!;
            Drafts.Draft = Draft;
            Stamper = new InvoiceStamper(Provider, Attempts, Issued, Drafts);
        }

        public DraftInvoice Draft { get; private set; }

        public Cliente Cliente { get; }

        public ScriptedStampProvider Provider { get; } = new();

        public InMemoryAttemptRepository Attempts { get; } = new();

        public InMemoryIssuedInvoiceRepository Issued { get; } = new();

        public InMemoryDraftRepository Drafts { get; } = new();

        public InvoiceStamper Stamper { get; }

        public void UseDraft(DraftInvoice draft)
        {
            Draft = draft;
            Drafts.Draft = draft;
        }

        public static string OldRequestBody() => LegacyStampRequestBodies.WithoutFiscalData;

        public Task<StampOutcome> StampAsync() => Stamper.StampAsync(Draft, Cliente, Request(), Now);

        public Task<StampOutcome> VerifyAsync() => Stamper.VerifyAsync(Draft, Cliente, Now);

        public StampAttempt ResolvedAttempt(StampAttemptStatus status)
        {
            var body = JsonSerializer.Serialize(
                Request(),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var attempt = StampAttempt.Start(DraftId, Guid.NewGuid(), body, Now);
            switch (status)
            {
                case StampAttemptStatus.Stamped:
                    attempt.MarkStamped("UUID-LEFT", "F-LEFT", "provider-left", Now);
                    break;
                case StampAttemptStatus.Rejected:
                    attempt.MarkRejected(StampMessages.Rejected, Now);
                    break;
            }

            return attempt;
        }

        private static StampRequest Request() => new(
            EmisorRfc: "ABC120101AB1",
            EmisorLegalName: "Distribuidora del Norte, S.A. de C.V.",
            EmisorRegimenFiscal: "601",
            EmisorExpeditionPostalCode: "64000",
            EmisorSerie: "F",
            ReceptorRfc: "XAXX010101000",
            ReceptorLegalName: "Comercializadora del Valle, S.A. de C.V.",
            ReceptorPostalCode: "64000",
            ReceptorRegimenFiscal: "601",
            UsoCfdi: "G03",
            Subtotal: 100m,
            Taxes: 16m,
            Total: 116m,
            Concepts: [new StampRequestConcept("01010101", "H87", "Martillo", 1m, 100m, 0.16m, "Pieza")],
            IssuedAt: Now);
    }

    private sealed class ScriptedStampProvider : IStampProvider
    {
        private readonly Queue<Func<StampRequest, Guid, StampResult>> _steps = new();
        private Result<StampResult?> _lookupResult = Result<StampResult?>.Success(null);

        public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

        public List<(Guid Key, StampRequest Request)> Calls { get; } = [];

        public List<StampLookupCriteria> Lookups { get; } = [];

        public Action? OnStamp { get; set; }

        public ScriptedStampProvider ThenStamped(string uuid, string folio, string providerInvoiceId)
        {
            _steps.Enqueue((_, _) => StampResult.Stamped(uuid, folio, providerInvoiceId));
            return this;
        }

        public ScriptedStampProvider ThenUncertain()
        {
            _steps.Enqueue((_, _) => StampResult.Uncertain(StampMessages.Uncertain));
            return this;
        }

        public ScriptedStampProvider ThenRejected(string message)
        {
            _steps.Enqueue((_, _) => StampResult.Rejected(message));
            return this;
        }

        public ScriptedStampProvider ThenTimeout()
        {
            _steps.Enqueue((_, _) => throw new TimeoutException("El proveedor no respondió."));
            return this;
        }

        public ScriptedStampProvider FoundWhenLookingUp(StampResult result)
        {
            _lookupResult = Result<StampResult?>.Success(result);
            return this;
        }

        public ScriptedStampProvider FoundNothingWhenLookingUp()
        {
            _lookupResult = Result<StampResult?>.Success(null);
            return this;
        }

        public ScriptedStampProvider LookupFails(string message)
        {
            _lookupResult = Result<StampResult?>.Failure([new("Timbrado", message)]);
            return this;
        }

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            OnStamp?.Invoke();
            Calls.Add((idempotencyKey, request));

            if (_steps.Count == 0)
            {
                return Task.FromResult(StampResult.Uncertain(StampMessages.Uncertain));
            }

            var step = _steps.Dequeue();
            return Task.FromResult(step(request, idempotencyKey));
        }

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default)
        {
            Lookups.Add(criteria);
            return Task.FromResult(_lookupResult);
        }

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
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class InMemoryAttemptRepository : IStampAttemptRepository
    {
        public List<StampAttempt> All { get; } = [];

        public StampAttempt? UnresolvedFor(int draftInvoiceId) =>
            All.LastOrDefault(attempt => attempt.DraftInvoiceId == draftInvoiceId && !attempt.IsResolved);

        public Task<StampAttempt?> GetUnresolvedAsync(
            int draftInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UnresolvedFor(draftInvoiceId));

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

    private sealed class InMemoryIssuedInvoiceRepository : IIssuedInvoiceRepository
    {
        public List<IssuedInvoice> Invoices { get; } = [];

        public Task<IReadOnlyList<IssuedInvoice>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IssuedInvoice>>(Invoices);

        public Task<IssuedInvoice?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Invoices.FirstOrDefault(invoice => invoice.Id == id));

        public Task<IssuedInvoice?> GetByUuidAsync(string uuid, CancellationToken cancellationToken = default) =>
            Task.FromResult(Invoices.FirstOrDefault(invoice => invoice.Uuid == uuid));

        public Task AddAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default)
        {
            Invoices.Add(invoice);
            return Task.CompletedTask;
        }

        public Task SaveAsync(IssuedInvoice invoice, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryDraftRepository : IDraftInvoiceRepository
    {
        public DraftInvoice? Draft { get; set; }

        public bool Deleted { get; private set; }

        public Task<DraftInvoice> CreateAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<DraftInvoice> CreateAsync(
            DraftOrigin origin,
            decimal? factorValue,
            string? originCfdiUuid = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DraftInvoice?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Draft?.Id == id ? Draft : null);

        public Task<IReadOnlyList<DraftInvoice>> ListUncertainAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DraftInvoice>>(
                Draft is { IsStampUncertain: true } ? [Draft] : []);

        public Task SaveAsync(DraftInvoice draft, CancellationToken cancellationToken = default)
        {
            Draft = draft;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            Deleted = true;
            Draft = null;
            return Task.CompletedTask;
        }
    }
}
