using Facturas.Domain;
using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Tests.Facturacion;

public class InvoiceEmailSenderTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0);

    [Fact]
    public async Task Sending_a_stamped_invoice_uses_the_client_email_and_records_the_result()
    {
        var scenario = new Scenario();
        scenario.Provider.CanSendEmail = true;

        var outcome = await scenario.SendAsync();

        Assert.True(outcome.Sent);
        Assert.Contains("cliente@example.com", outcome.Message);
        Assert.Equal(("provider-1", "cliente@example.com"), Assert.Single(scenario.Provider.Sent));
        Assert.Equal(EmailStatus.Sent, scenario.Invoice.EmailStatus);
        Assert.Equal("cliente@example.com", scenario.Invoice.EmailRecipient);
        Assert.Equal(Now, scenario.Invoice.EmailSentAt);
        Assert.True(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_cancelled_invoice_is_not_sent_and_the_message_says_why()
    {
        var scenario = new Scenario();
        scenario.Provider.CanSendEmail = true;
        scenario.Invoice.ApplyStatus(
            new InvoiceStatusSnapshot(
                SatInvoiceStatus.Cancelled,
                SatCancellationStatus.CancelledWithAcceptance,
                "Cancelado con aceptación",
                "No cancelable"),
            Now);

        var outcome = await scenario.SendAsync();

        Assert.False(outcome.Sent);
        Assert.Equal(EmailMessages.Cancelled, outcome.Message);
        Assert.Empty(scenario.Provider.Sent);
        Assert.False(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_client_without_email_cannot_be_sent_and_the_message_says_what_is_missing()
    {
        var scenario = new Scenario(email: string.Empty);
        scenario.Provider.CanSendEmail = true;

        var outcome = await scenario.SendAsync();

        Assert.False(outcome.Sent);
        Assert.Contains("no tiene correo registrado", outcome.Message);
        Assert.Empty(scenario.Provider.Sent);
        Assert.Equal(EmailStatus.NotSent, scenario.Invoice.EmailStatus);
        Assert.False(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_provider_without_email_capability_is_not_called_and_the_message_offers_the_downloads()
    {
        var scenario = new Scenario();
        scenario.Provider.CanSendEmail = false;

        var outcome = await scenario.SendAsync();

        Assert.False(outcome.Sent);
        Assert.Contains("no permite enviar correo", outcome.Message);
        Assert.Contains("Descarga el XML y el PDF", outcome.Message);
        Assert.Empty(scenario.Provider.Sent);
        Assert.Equal(EmailStatus.NotSent, scenario.Invoice.EmailStatus);
        Assert.False(scenario.Repository.Saved);
    }

    [Fact]
    public async Task A_failed_send_is_recorded_with_the_provider_reason()
    {
        var scenario = new Scenario();
        scenario.Provider.CanSendEmail = true;
        scenario.Provider.SendResult = Result.Failure(
            [new ValidationError("Timbrado", "Fiscalapi rechazó la API key.")]);

        var outcome = await scenario.SendAsync();

        Assert.False(outcome.Sent);
        Assert.Equal("No se pudo enviar la factura por correo. Fiscalapi rechazó la API key.", outcome.Message);
        Assert.Equal(EmailStatus.Failed, scenario.Invoice.EmailStatus);
        Assert.Equal("Fiscalapi rechazó la API key.", scenario.Invoice.EmailFailureReason);
        Assert.Null(scenario.Invoice.EmailSentAt);
        Assert.True(scenario.Repository.Saved);
    }

    [Fact]
    public async Task An_invoice_without_provider_id_is_not_sent()
    {
        var scenario = new Scenario(providerInvoiceId: string.Empty);
        scenario.Provider.CanSendEmail = true;

        var outcome = await scenario.SendAsync();

        Assert.False(outcome.Sent);
        Assert.Contains("no tiene identificador del Proveedor de timbrado", outcome.Message);
        Assert.Empty(scenario.Provider.Sent);
        Assert.False(scenario.Repository.Saved);
    }

    private sealed class Scenario
    {
        public Scenario(string email = "cliente@example.com", string providerInvoiceId = "provider-1")
        {
            Cliente = Cliente.Create(new ClienteData(
                Rfc: "XAXX010101000",
                LegalName: "Comercializadora del Valle, S.A. de C.V.",
                PostalCode: "64000",
                RegimenFiscal: "601",
                UsoCfdi: "G03",
                Email: email)).Value!;

            var draft = DraftInvoice.Create(Now);
            draft.SetCliente(7, "G03");
            draft.AddConcept(new DraftConceptData("01010101", "H87", "Martillo", 1m, 100m, 0.16m));

            Invoice = IssuedInvoice.Create(
                draft,
                Cliente,
                StampResult.Stamped("UUID-1", "F-1", providerInvoiceId),
                Now).Value!;

            Sender = new InvoiceEmailSender(Provider, Repository, new NoPaymentsRepository());
        }

        public Cliente Cliente { get; }

        public IssuedInvoice Invoice { get; }

        public FakeStampProvider Provider { get; } = new();

        public InMemoryIssuedInvoiceRepository Repository { get; } = new();

        public InvoiceEmailSender Sender { get; }

        public Task<EmailDeliveryOutcome> SendAsync() => Sender.SendAsync(Invoice, Cliente, Now);
    }

    private sealed class FakeStampProvider : IStampProvider
    {
        public bool CanSendEmail { get; set; }

        public Result SendResult { get; set; } = Result.Success();

        public List<(string ProviderInvoiceId, string Email)> Sent { get; } = [];

        public StampProviderCapabilities Capabilities => new(CanSendEmail, CanQueryStatus: false);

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
            Sent.Add((providerInvoiceId, email));
            return Task.FromResult(SendResult);
        }

        public Task<CancellationProviderResult> CancelAsync(
            string providerInvoiceId,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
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
}
