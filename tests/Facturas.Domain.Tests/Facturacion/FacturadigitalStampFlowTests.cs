using System.Text;
using System.Text.Json;
using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;
using Facturas.Domain.Emisores;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class FacturadigitalStampFlowTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0);

    [Fact]
    public async Task An_uncertain_result_without_idempotency_is_not_retried_and_keeps_reported_fields()
    {
        var scenario = new InvoiceScenario();
        scenario.Provider.Then(StampResult.Uncertain("5034", series: "A", folio: "1001", providerInvoiceId: null));

        var outcome = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Uncertain, outcome.Status);
        Assert.Single(scenario.Provider.Calls);
        var attempt = Assert.Single(scenario.Attempts.All);
        Assert.Equal(StampAttemptStatus.Uncertain, attempt.Status);
        Assert.Equal("Facturadigital", attempt.ProviderName);
        Assert.Equal("A", attempt.Series);
        Assert.Equal("1001", attempt.Folio);
        Assert.True(scenario.Draft.IsStampUncertain);
    }

    [Fact]
    public async Task Verification_with_context_uuid_resolves_as_stamped_without_resending()
    {
        var scenario = new InvoiceScenario();
        scenario.Provider.Then(StampResult.Uncertain(
            "El PAC sí timbró",
            uuid: "UUID-9",
            series: "A",
            folio: "1001",
            providerInvoiceId: "UUID-9"));
        await scenario.StampAsync();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-9", outcome.Invoice!.Uuid);
        Assert.Equal("1001", outcome.Invoice.Folio);
        Assert.Equal("A", outcome.Invoice.Series);
        Assert.Equal("Facturadigital", outcome.Invoice.ProviderName);
        Assert.Equal("ABC120101AB1", outcome.Invoice.EmisorRfc);
        Assert.Single(scenario.Provider.Calls);
        Assert.Empty(scenario.Provider.Lookups);
    }

    [Fact]
    public async Task Verification_searches_by_series_and_folio_before_resending()
    {
        var scenario = new InvoiceScenario();
        scenario.Provider.Then(StampResult.Uncertain("5034", series: "A", folio: "1001"));
        await scenario.StampAsync();
        scenario.Provider.LookupFinds(StampResult.Stamped("UUID-FOUND", "1001", "UUID-FOUND", "A"));

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-FOUND", outcome.Invoice!.Uuid);
        Assert.Single(scenario.Provider.Calls);
        var lookup = Assert.Single(scenario.Provider.Lookups);
        Assert.Equal("Facturadigital", lookup.ProviderName);
        Assert.Equal("A", lookup.Series);
        Assert.Equal("1001", lookup.Folio);
    }

    [Fact]
    public async Task Verification_resends_once_with_explicit_folio_and_the_same_fixed_date_when_not_found()
    {
        var scenario = new InvoiceScenario();
        scenario.Provider.Then(StampResult.Uncertain("5034", series: "A", folio: "1001"));
        await scenario.StampAsync();
        scenario.Provider.FoundNothing();
        scenario.Provider.Then(StampResult.Stamped("UUID-PREVIO", "1001", "UUID-PREVIO", "A"));

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("UUID-PREVIO", outcome.Invoice!.Uuid);
        Assert.Equal(2, scenario.Provider.Calls.Count);
        Assert.Equal("1001", scenario.Provider.Calls[1].Request.Folio);
        Assert.Equal(Now, scenario.Provider.Calls[1].Request.IssuedAt);
        Assert.Equal(scenario.Provider.Calls[0].Key, scenario.Provider.Calls[1].Key);
        Assert.Single(scenario.Provider.Lookups);
    }

    [Fact]
    public async Task Verification_without_series_or_folio_stays_blocked_without_resend()
    {
        var scenario = new InvoiceScenario();
        scenario.Provider.Then(StampResult.Uncertain("5034"));
        await scenario.StampAsync();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Uncertain, outcome.Status);
        Assert.Equal(StampMessages.UncertainWithoutFolio, outcome.Message);
        Assert.Single(scenario.Provider.Calls);
        Assert.Empty(scenario.Provider.Lookups);
        Assert.True(scenario.Draft.IsStampUncertain);
    }

    [Fact]
    public async Task Verification_with_only_folio_blocks_without_resending()
    {
        var scenario = new InvoiceScenario();
        scenario.Provider.Then(StampResult.Uncertain("5034", folio: "1001"));
        await scenario.StampAsync();

        var outcome = await scenario.VerifyAsync();

        Assert.Equal(StampOutcomeStatus.Uncertain, outcome.Status);
        Assert.Equal(StampMessages.UncertainWithoutFolio, outcome.Message);
        Assert.Single(scenario.Provider.Calls);
        Assert.Single(scenario.Provider.Lookups);
    }

    [Fact]
    public async Task A_stamped_invoice_keeps_provider_emisor_rfc_xml_and_pdf()
    {
        var scenario = new InvoiceScenario();
        var xml = Encoding.UTF8.GetBytes("<cfdi />");
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.4");
        scenario.Provider.Then(StampResult.Stamped(
            "UUID-1",
            "1001",
            "UUID-1",
            "A",
            xmlFile: new StampFile(xml, "UUID-1.xml", "application/xml"),
            pdfFile: new StampFile(pdf, "UUID-1.pdf", "application/pdf")));

        var outcome = await scenario.StampAsync();

        Assert.Equal(StampOutcomeStatus.Stamped, outcome.Status);
        Assert.Equal("Facturadigital", outcome.Invoice!.ProviderName);
        Assert.Equal("ABC120101AB1", outcome.Invoice.EmisorRfc);
        Assert.Equal(xml, outcome.Invoice.XmlContent);
        Assert.Equal(pdf, outcome.Invoice.PdfContent);
        Assert.Equal("Facturadigital", Assert.Single(scenario.Attempts.All).ProviderName);
    }

    [Fact]
    public async Task An_uncertain_payment_is_not_retried_and_verification_resends_with_explicit_folio()
    {
        var scenario = new PaymentScenario();
        scenario.Provider.ThenPayment(StampResult.Uncertain("5034", series: "P", folio: "318"));
        var uncertain = await scenario.Stamper.StampAsync(
            scenario.Payment,
            scenario.Cliente,
            scenario.Emisor,
            Now);

        Assert.Equal(PaymentStampOutcomeStatus.Uncertain, uncertain.Status);
        Assert.Single(scenario.Provider.PaymentCalls);
        var attempt = Assert.Single(scenario.Attempts.All);
        Assert.Equal("P", attempt.Series);
        Assert.Equal("318", attempt.Folio);
        Assert.Equal("Facturadigital", attempt.ProviderName);

        scenario.Provider.FoundNothing();
        var xml = Encoding.UTF8.GetBytes("<cfdi:Comprobante />");
        scenario.Provider.ThenPayment(StampResult.Stamped(
            "UUID-CP",
            "318",
            "UUID-CP",
            "P",
            xmlFile: new StampFile(xml, "UUID-CP.xml", "application/xml")));

        var verified = await scenario.Stamper.VerifyAsync(scenario.Payment, Now);

        Assert.Equal(PaymentStampOutcomeStatus.Stamped, verified.Status);
        Assert.Equal(2, scenario.Provider.PaymentCalls.Count);
        Assert.Equal("318", scenario.Provider.PaymentCalls[1].Request.Folio);
        Assert.Equal(Now, scenario.Provider.PaymentCalls[1].Request.IssuedAt);
        var complement = scenario.Payment.ActiveComplement!;
        Assert.Equal("UUID-CP", complement.Uuid);
        Assert.Equal("Facturadigital", complement.ProviderName);
        Assert.Equal("ABC120101AB1", complement.EmisorRfc);
        Assert.Equal("XAXX010101000", complement.ReceptorRfc);
        Assert.Equal(0m, complement.Total);
        Assert.Equal(xml, complement.XmlContent);
    }

    private sealed class InvoiceScenario
    {
        public InvoiceScenario()
        {
            Draft = DraftInvoice.Create(Now);
            Draft.SetCliente(7, "G03");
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

        public DraftInvoice Draft { get; }

        public Cliente Cliente { get; }

        public ScriptedProvider Provider { get; } = new();

        public InMemoryAttempts Attempts { get; } = new();

        public InMemoryIssued Issued { get; } = new();

        public InMemoryDrafts Drafts { get; } = new();

        public InvoiceStamper Stamper { get; }

        public Task<StampOutcome> StampAsync() => Stamper.StampAsync(Draft, Cliente, Request(), Now);

        public Task<StampOutcome> VerifyAsync() => Stamper.VerifyAsync(Draft, Cliente, Now);

        private static StampRequest Request() => new(
            EmisorRfc: "ABC120101AB1",
            EmisorLegalName: "Distribuidora del Norte, S.A. de C.V.",
            EmisorRegimenFiscal: "601",
            EmisorExpeditionPostalCode: "64000",
            EmisorSerie: "A",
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

    private sealed class PaymentScenario
    {
        public PaymentScenario()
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
                Serie: "P")).Value!;
            var draft = DraftInvoice.Create(Now);
            draft.SetCliente(Cliente.Id, Cliente.UsoCfdi);
            draft.SetMetodoPago(MetodoPagoCatalog.Ppd);
            draft.SetMoneda(MonedaCatalog.Mxn);
            draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));
            var invoice = IssuedInvoice.Create(
                draft,
                Cliente,
                StampResult.Stamped(Guid.NewGuid().ToString(), "F-1", "provider-f1"),
                Now,
                series: "F",
                providerName: "Facturadigital",
                emisorRfc: Emisor.Rfc).Value!;
            invoice.AssignId(1);

            Payment = Payment.Create(
                Cliente,
                Now,
                FormaPagoCatalog.Transferencia,
                MonedaCatalog.Mxn,
                116m,
                "SPEI-1",
                Now).Value!;
            Payment.AddDocument(invoice, "F", 1, 116m, 116m, 0m, 100m);
            Payment.AssignId(1);
            Stamper = new PaymentStamper(Provider, Attempts, Repositories);
        }

        public Cliente Cliente { get; }

        public Emisor Emisor { get; }

        public Payment Payment { get; }

        public ScriptedProvider Provider { get; } = new();

        public InMemoryAttempts Attempts { get; } = new();

        public InMemoryPayments Repositories { get; } = new();

        public PaymentStamper Stamper { get; }
    }

    private sealed class ScriptedProvider : IStampProvider
    {
        private readonly Queue<StampResult> _invoiceResults = new();
        private readonly Queue<StampResult> _paymentResults = new();
        private Result<StampResult?> _lookup = Result<StampResult?>.Success(null);

        public string CurrentProviderName => "Facturadigital";

        public StampProviderCapabilities Capabilities =>
            new(CanSendEmail: true, CanQueryStatus: true, SupportsIdempotentRetry: false);

        public List<(Guid Key, StampRequest Request)> Calls { get; } = [];

        public List<(Guid Key, PaymentStampRequest Request)> PaymentCalls { get; } = [];

        public List<StampLookupCriteria> Lookups { get; } = [];

        public List<PaymentLookupCriteria> PaymentLookups { get; } = [];

        public ScriptedProvider Then(StampResult result)
        {
            _invoiceResults.Enqueue(result);
            return this;
        }

        public ScriptedProvider ThenPayment(StampResult result)
        {
            _paymentResults.Enqueue(result);
            return this;
        }

        public ScriptedProvider FoundNothing()
        {
            _lookup = Result<StampResult?>.Success(null);
            return this;
        }

        public ScriptedProvider LookupFinds(StampResult result)
        {
            _lookup = Result<StampResult?>.Success(result);
            return this;
        }

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            Calls.Add((idempotencyKey, request));
            return Task.FromResult(_invoiceResults.Count > 0
                ? _invoiceResults.Dequeue()
                : StampResult.Uncertain("sin respuesta"));
        }

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default)
        {
            Lookups.Add(criteria);
            return Task.FromResult(_lookup);
        }

        public Task<StampResult> StampPaymentAsync(
            PaymentStampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            PaymentCalls.Add((idempotencyKey, request));
            return Task.FromResult(_paymentResults.Count > 0
                ? _paymentResults.Dequeue()
                : StampResult.Uncertain("sin respuesta"));
        }

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default)
        {
            PaymentLookups.Add(criteria);
            return Task.FromResult(_lookup);
        }

        public Task<Result<StampFile>> DownloadXmlAsync(string providerInvoiceId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<StampFile>> DownloadPdfAsync(string providerInvoiceId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result> SendEmailAsync(string providerInvoiceId, string email, CancellationToken cancellationToken = default) =>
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

    private sealed class InMemoryAttempts : IStampAttemptRepository
    {
        public List<StampAttempt> All { get; } = [];

        public Task<StampAttempt?> GetUnresolvedAsync(int draftInvoiceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt =>
                attempt.DraftInvoiceId == draftInvoiceId && !attempt.IsResolved));

        public Task<StampAttempt?> GetLatestAsync(int draftInvoiceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt => attempt.DraftInvoiceId == draftInvoiceId));

        public Task<StampAttempt?> GetUnresolvedForPaymentAsync(int paymentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt =>
                attempt.PaymentId == paymentId && !attempt.IsResolved));

        public Task<StampAttempt?> GetLatestForPaymentAsync(int paymentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(All.LastOrDefault(attempt => attempt.PaymentId == paymentId));

        public Task AddAsync(StampAttempt attempt, CancellationToken cancellationToken = default)
        {
            All.Add(attempt);
            return Task.CompletedTask;
        }

        public Task SaveAsync(StampAttempt attempt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryIssued : IIssuedInvoiceRepository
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

    private sealed class InMemoryDrafts : IDraftInvoiceRepository
    {
        public DraftInvoice? Draft { get; set; }

        public Task<DraftInvoice> CreateAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<DraftInvoice> CreateAsync(
            DraftOrigin origin,
            decimal? factorValue,
            string? originCfdiUuid = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<DraftInvoice?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Draft?.Id == id ? Draft : null);

        public Task<IReadOnlyList<DraftInvoice>> ListUncertainAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DraftInvoice>>([]);

        public Task SaveAsync(DraftInvoice draft, CancellationToken cancellationToken = default)
        {
            Draft = draft;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            Draft = null;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryPayments : IPaymentRepository
    {
        private readonly List<Payment> _payments = [];

        public Task<IReadOnlyList<Payment>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Payment>>(_payments);

        public Task<Payment?> GetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_payments.FirstOrDefault(payment => payment.Id == id));

        public Task<int> AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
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
