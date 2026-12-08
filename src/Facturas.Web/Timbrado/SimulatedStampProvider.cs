using System.Text;
using Facturas.Domain;
using Facturas.Domain.Timbrado;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Proveedor de timbrado simulado: devuelve un UUID y un folio sin salir a la red.
/// Se usa como doble explícito en las pruebas y en el humo local sin credenciales.
/// </summary>
public sealed class SimulatedStampProvider : IStampProvider
{
    private static int _folio;

    public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

    public Task<StampResult> StampAsync(StampRequest request, CancellationToken cancellationToken = default)
    {
        var uuid = Guid.NewGuid().ToString().ToUpperInvariant();
        var folio = $"SIM-{Interlocked.Increment(ref _folio):D6}";
        return Task.FromResult(StampResult.Stamped(uuid, folio, folio));
    }

    public Task<Result<StampFile>> DownloadXmlAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default)
    {
        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" Version="4.0" Folio="{providerInvoiceId}">
              <cfdi:Complemento />
            </cfdi:Comprobante>
            """;
        var file = new StampFile(
            Encoding.UTF8.GetBytes(xml),
            $"{providerInvoiceId}.xml",
            "application/xml");
        return Task.FromResult(Result<StampFile>.Success(file));
    }

    public Task<Result<StampFile>> DownloadPdfAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default)
    {
        var pdf = Encoding.ASCII.GetBytes($"%PDF-1.4\n% Factura simulada {providerInvoiceId}\n%%EOF");
        var file = new StampFile(pdf, $"{providerInvoiceId}.pdf", "application/pdf");
        return Task.FromResult(Result<StampFile>.Success(file));
    }
}
