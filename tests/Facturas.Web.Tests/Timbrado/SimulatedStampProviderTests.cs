using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class SimulatedStampProviderTests
{
    [Fact]
    public async Task Stamp_returns_a_stamped_result_with_uuid_and_folio()
    {
        var provider = new SimulatedStampProvider();

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.True(Guid.TryParse(result.Uuid, out _));
        Assert.False(string.IsNullOrWhiteSpace(result.Folio));
    }

    [Fact]
    public async Task Each_stamp_returns_a_different_uuid_and_folio()
    {
        var provider = new SimulatedStampProvider();

        var first = await provider.StampAsync(Request(), Guid.NewGuid());
        var second = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.NotEqual(first.Uuid, second.Uuid);
        Assert.NotEqual(first.Folio, second.Folio);
    }

    [Fact]
    public async Task Stamp_returns_a_provider_invoice_id_so_the_files_can_be_downloaded()
    {
        var provider = new SimulatedStampProvider();

        var result = await provider.StampAsync(Request(), Guid.NewGuid());

        Assert.Equal(result.Folio, result.ProviderInvoiceId);
        var xml = await provider.DownloadXmlAsync(result.ProviderInvoiceId!);
        var pdf = await provider.DownloadPdfAsync(result.ProviderInvoiceId!);
        Assert.True(xml.IsSuccess);
        Assert.True(pdf.IsSuccess);
        Assert.Equal("application/xml", xml.Value!.ContentType);
        Assert.Equal("application/pdf", pdf.Value!.ContentType);
    }

    [Fact]
    public async Task Reusing_the_idempotency_key_returns_the_original_stamp_without_stamping_again()
    {
        var provider = new SimulatedStampProvider();
        var key = Guid.NewGuid();

        var first = await provider.StampAsync(Request(), key);
        var second = await provider.StampAsync(Request(), key);

        Assert.Equal(first.Uuid, second.Uuid);
        Assert.Equal(first.Folio, second.Folio);
    }

    [Fact]
    public async Task FindStamped_returns_the_stamped_invoice_for_the_recipient_and_dates()
    {
        var provider = new SimulatedStampProvider();
        var stamped = await provider.StampAsync(Request(), Guid.NewGuid());

        var result = await provider.FindStampedAsync(new StampLookupCriteria(
            EmisorRfc: "ABC120101AB1",
            ReceptorRfc: "XAXX010101000",
            Total: 116m,
            Concepts: [new StampRequestConcept("01010101", "H87", "Martillo", 1m, 100m, 0.16m)],
            From: DateTime.Now.AddMinutes(-5),
            To: DateTime.Now.AddMinutes(5)));

        Assert.True(result.IsSuccess);
        Assert.Equal(stamped.Uuid, result.Value!.Uuid);
    }

    [Fact]
    public void The_simulated_provider_does_not_claim_email_but_does_support_status()
    {
        var provider = new SimulatedStampProvider();

        Assert.False(provider.Capabilities.CanSendEmail);
        Assert.True(provider.Capabilities.CanQueryStatus);
    }

    [Fact]
    public async Task A_simulated_cancellation_is_confirmed_by_the_status_query()
    {
        var provider = new SimulatedStampProvider();
        var stamped = await provider.StampAsync(Request(), Guid.NewGuid());

        var cancellation = await provider.CancelAsync(
            stamped.ProviderInvoiceId!,
            "02",
            replacementUuid: null);
        var status = await provider.GetStatusAsync(stamped.ProviderInvoiceId!);

        Assert.Equal(CancellationProviderStatus.Requested, cancellation.Status);
        Assert.False(string.IsNullOrWhiteSpace(cancellation.AcknowledgementBase64));
        Assert.True(status.IsSuccess);
        Assert.Equal(SatInvoiceStatus.Cancelled, status.Value!.Status);
        Assert.Equal("No cancelable", status.Value.CancelableStatus);
        var recorded = Assert.Single(provider.Cancellations);
        Assert.Equal("02", recorded.ReasonCode);
    }

    [Fact]
    public async Task The_simulated_provider_reports_a_vigente_invoice_before_cancellation()
    {
        var provider = new SimulatedStampProvider();

        var status = await provider.GetStatusAsync("SIM-000001");

        Assert.True(status.IsSuccess);
        Assert.Equal(SatInvoiceStatus.Vigente, status.Value!.Status);
        Assert.Equal("Cancelable sin aceptación", status.Value.CancelableStatus);
    }

    [Fact]
    public async Task The_simulated_provider_can_send_email_when_it_declares_the_capability()
    {
        var provider = new SimulatedStampProvider(canSendEmail: true);
        var stamped = await provider.StampAsync(Request(), Guid.NewGuid());

        var result = await provider.SendEmailAsync(stamped.ProviderInvoiceId!, "cliente@example.com");

        Assert.True(provider.Capabilities.CanSendEmail);
        Assert.True(result.IsSuccess);
        Assert.Contains(("cliente@example.com", stamped.ProviderInvoiceId!), provider.SentEmails);
    }

    [Fact]
    public async Task The_simulated_provider_without_email_capability_refuses_to_send()
    {
        var provider = new SimulatedStampProvider();

        var result = await provider.SendEmailAsync("SIM-000001", "cliente@example.com");

        Assert.False(result.IsSuccess);
        Assert.Contains("no envía correo", Assert.Single(result.Errors).Message);
        Assert.Empty(provider.SentEmails);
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
        Concepts: [new StampRequestConcept("01010101", "H87", "Martillo", 1m, 100m, 0.16m)],
        IssuedAt: new DateTime(2026, 12, 7, 12, 0, 0));
}
