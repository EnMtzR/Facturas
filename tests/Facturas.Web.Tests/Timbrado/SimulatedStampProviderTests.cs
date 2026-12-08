using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class SimulatedStampProviderTests
{
    [Fact]
    public async Task Stamp_returns_a_stamped_result_with_uuid_and_folio()
    {
        var provider = new SimulatedStampProvider();

        var result = await provider.StampAsync(Request());

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.True(Guid.TryParse(result.Uuid, out _));
        Assert.False(string.IsNullOrWhiteSpace(result.Folio));
    }

    [Fact]
    public async Task Each_stamp_returns_a_different_uuid_and_folio()
    {
        var provider = new SimulatedStampProvider();

        var first = await provider.StampAsync(Request());
        var second = await provider.StampAsync(Request());

        Assert.NotEqual(first.Uuid, second.Uuid);
        Assert.NotEqual(first.Folio, second.Folio);
    }

    [Fact]
    public async Task Stamp_returns_a_provider_invoice_id_so_the_files_can_be_downloaded()
    {
        var provider = new SimulatedStampProvider();

        var result = await provider.StampAsync(Request());

        Assert.Equal(result.Folio, result.ProviderInvoiceId);
        var xml = await provider.DownloadXmlAsync(result.ProviderInvoiceId!);
        var pdf = await provider.DownloadPdfAsync(result.ProviderInvoiceId!);
        Assert.True(xml.IsSuccess);
        Assert.True(pdf.IsSuccess);
        Assert.Equal("application/xml", xml.Value!.ContentType);
        Assert.Equal("application/pdf", pdf.Value!.ContentType);
    }

    [Fact]
    public void The_simulated_provider_does_not_claim_optional_capabilities()
    {
        var provider = new SimulatedStampProvider();

        Assert.False(provider.Capabilities.CanSendEmail);
        Assert.False(provider.Capabilities.CanQueryStatus);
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
        Concepts: [new StampRequestConcept("01010101", "H87", "Martillo", 1m, 100m, 0.16m)]);
}
