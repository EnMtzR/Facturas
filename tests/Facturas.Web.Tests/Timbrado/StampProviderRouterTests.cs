using Facturas.Domain;
using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class StampProviderRouterTests
{
    [Fact]
    public async Task New_documents_use_the_current_provider_while_later_operations_route_by_saved_provider()
    {
        var fiscalapi = new RecordingProvider("Fiscalapi");
        var facturadigital = new RecordingProvider("Facturadigital");
        var router = new StampProviderRouter(
            "Fiscalapi",
            ("Fiscalapi", fiscalapi),
            ("Facturadigital", facturadigital),
            ("Simulado", new RecordingProvider("Simulado")));
        var request = new StampRequest(
            "ABC120101AB1", "Emisor", "601", "64000", "F", "XAXX010101000", "Receptor", "64000", "601",
            "G03", 100m, 16m, 116m, [], DateTime.Now);
        var reference = new StampDocumentReference(
            "Facturadigital",
            "UUID-1",
            "UUID-1",
            "ABC120101AB1",
            "XAXX010101000",
            116m);

        await router.StampAsync(request, Guid.NewGuid());
        await router.SendEmailAsync(reference, "cliente@example.com");
        await router.CancelAsync(reference, "02", null);
        await router.GetStatusAsync(reference);
        await router.FindStampedAsync(new StampLookupCriteria(
            "ABC120101AB1", "XAXX010101000", 116m, [], DateTime.Now, DateTime.Now,
            ProviderName: "Facturadigital"));

        Assert.Single(fiscalapi.Stamps);
        Assert.Single(facturadigital.Sent);
        Assert.Single(facturadigital.Cancellations);
        Assert.Equal(1, facturadigital.StatusCalls);
        Assert.Single(facturadigital.Lookups);
        Assert.Empty(facturadigital.Stamps);
        Assert.True(router.CapabilitiesFor("Facturadigital").CanSendEmail);
        Assert.Equal("Fiscalapi", router.CurrentProviderName);
    }

    [Fact]
    public async Task An_unknown_saved_provider_fails_with_a_clear_message()
    {
        var router = new StampProviderRouter(
            "Fiscalapi",
            ("Fiscalapi", new RecordingProvider("Fiscalapi")));
        var reference = new StampDocumentReference("Desconocido", "id", "uuid", "A", "B", 1m);

        var stamp = await router.StampAsync(
            new StampRequest("A", "B", "601", "64000", "F", "B", "C", "64000", "601", "G03", 1m, 0m, 1m, [], DateTime.Now),
            Guid.NewGuid(),
            "Desconocido");
        var status = await router.GetStatusAsync(reference);

        Assert.Equal(StampStatus.Rejected, stamp.Status);
        Assert.Contains("no está registrado", stamp.Message);
        Assert.False(status.IsSuccess);
        Assert.Contains("no está registrado", status.Errors[0].Message);
    }

    private sealed class RecordingProvider(string name) : IStampProvider
    {
        public string CurrentProviderName => name;

        public StampProviderCapabilities Capabilities =>
            new(CanSendEmail: true, CanQueryStatus: true, SupportsIdempotentRetry: true);

        public List<StampRequest> Stamps { get; } = [];

        public List<(string Email, StampDocumentReference Reference)> Sent { get; } = [];

        public List<(string Reason, StampDocumentReference Reference)> Cancellations { get; } = [];

        public List<StampLookupCriteria> Lookups { get; } = [];

        public int StatusCalls { get; private set; }

        public Task<StampResult> StampAsync(
            StampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            Stamps.Add(request);
            return Task.FromResult(StampResult.Stamped("UUID", "1", "id"));
        }

        public Task<Result<StampResult?>> FindStampedAsync(
            StampLookupCriteria criteria,
            CancellationToken cancellationToken = default)
        {
            Lookups.Add(criteria);
            return Task.FromResult(Result<StampResult?>.Success(null));
        }

        public Task<StampResult> StampPaymentAsync(
            PaymentStampRequest request,
            Guid idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(StampResult.Stamped("UUID", "1", "id"));

        public Task<Result<StampResult?>> FindStampedPaymentAsync(
            PaymentLookupCriteria criteria,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampResult?>.Success(null));

        public Task<Result<StampFile>> DownloadXmlAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampFile>.Success(new StampFile([], "x.xml", "application/xml")));

        public Task<Result<StampFile>> DownloadPdfAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<StampFile>.Success(new StampFile([], "x.pdf", "application/pdf")));

        public Task<Result> SendEmailAsync(
            string providerInvoiceId,
            string email,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public Task<Result> SendEmailAsync(
            StampDocumentReference reference,
            string email,
            CancellationToken cancellationToken = default)
        {
            Sent.Add((email, reference));
            return Task.FromResult(Result.Success());
        }

        public Task<CancellationProviderResult> CancelAsync(
            string providerInvoiceId,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CancellationProviderResult.Requested(null, "ok"));

        public Task<CancellationProviderResult> CancelAsync(
            StampDocumentReference reference,
            string reasonCode,
            string? replacementUuid,
            CancellationToken cancellationToken = default)
        {
            Cancellations.Add((reasonCode, reference));
            return Task.FromResult(CancellationProviderResult.Requested(null, "ok"));
        }

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            string providerInvoiceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<InvoiceStatusSnapshot>.Success(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None)));

        public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
            StampDocumentReference reference,
            CancellationToken cancellationToken = default)
        {
            StatusCalls++;
            return Task.FromResult(Result<InvoiceStatusSnapshot>.Success(
                new InvoiceStatusSnapshot(SatInvoiceStatus.Vigente, SatCancellationStatus.None)));
        }
    }
}
