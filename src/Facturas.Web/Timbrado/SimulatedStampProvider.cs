using System.Text;
using Facturas.Domain;
using Facturas.Domain.Timbrado;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Proveedor de timbrado simulado: devuelve un UUID y un folio sin salir a la red.
/// Se usa como doble explícito en las pruebas y en el humo local sin credenciales.
/// Recuerda cada llave de idempotencia para devolver el mismo resultado en un reintento.
/// </summary>
public sealed class SimulatedStampProvider : IStampProvider
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, StampResult> _results = [];
    private readonly List<SimulatedInvoice> _stamped = [];
    private int _folio;

    public StampProviderCapabilities Capabilities => StampProviderCapabilities.None;

    public Task<StampResult> StampAsync(
        StampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_results.TryGetValue(idempotencyKey, out var existing))
            {
                return Task.FromResult(existing);
            }

            var uuid = Guid.NewGuid().ToString().ToUpperInvariant();
            var folio = $"SIM-{Interlocked.Increment(ref _folio):D6}";
            var result = StampResult.Stamped(uuid, folio, folio);
            _results[idempotencyKey] = result;
            _stamped.Add(new SimulatedInvoice(
                request.EmisorRfc,
                request.ReceptorRfc,
                request.Total,
                DateTime.Now,
                result));
            return Task.FromResult(result);
        }
    }

    public Task<Result<StampResult?>> FindStampedAsync(
        StampLookupCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var candidates = _stamped
                .Where(invoice =>
                    string.Equals(invoice.EmisorRfc, criteria.EmisorRfc, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(invoice.ReceptorRfc, criteria.ReceptorRfc, StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs(invoice.Total - criteria.Total) < 0.01m &&
                    invoice.StampedAt >= criteria.From &&
                    invoice.StampedAt <= criteria.To)
                .ToList();

            if (candidates.Count > 1)
            {
                return Task.FromResult(Result<StampResult?>.Failure(
                    [new ValidationError("Timbrado", "Hay más de una factura con los mismos datos; no se puede verificar.")]));
            }

            return Task.FromResult(Result<StampResult?>.Success(candidates.SingleOrDefault()?.Result));
        }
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

    private sealed record SimulatedInvoice(
        string EmisorRfc,
        string ReceptorRfc,
        decimal Total,
        DateTime StampedAt,
        StampResult Result);
}
