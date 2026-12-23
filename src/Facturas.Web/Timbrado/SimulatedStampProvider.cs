using System.Text;
using Facturas.Domain;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Proveedor de timbrado simulado: devuelve un UUID y un folio sin salir a la red.
/// Se usa como doble explícito en las pruebas y en el humo local sin credenciales.
/// Recuerda cada llave de idempotencia para devolver el mismo resultado en un reintento.
/// Por omisión no declara correo; la variante con correo permite probar el flujo cuando el
/// proveedor sí puede enviar. La cancelación se acepta y la consulta de estado la confirma.
/// </summary>
public sealed class SimulatedStampProvider(bool canSendEmail = false) : IStampProvider
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, StampResult> _results = [];
    private readonly List<SimulatedInvoice> _stamped = [];
    private readonly List<SimulatedPayment> _stampedPayments = [];
    private readonly List<(string Email, string ProviderInvoiceId)> _sentEmails = [];
    private readonly Dictionary<string, SimulatedCancellation> _cancellations = [];
    private int _folio;

    public string CurrentProviderName => StampProviderNames.Simulated;

    public StampProviderCapabilities Capabilities =>
        new(CanSendEmail: canSendEmail, CanQueryStatus: true, SupportsIdempotentRetry: true);

    public IReadOnlyList<(string Email, string ProviderInvoiceId)> SentEmails
    {
        get
        {
            lock (_gate)
            {
                return _sentEmails.ToList();
            }
        }
    }

    public IReadOnlyList<SimulatedCancellation> Cancellations
    {
        get
        {
            lock (_gate)
            {
                return _cancellations.Values.ToList();
            }
        }
    }

    /// <summary>
    /// Estado que la consulta reporta después de una cancelación simulada. Por omisión se
    /// confirma de inmediato, como en el ambiente de pruebas de Fiscalapi.
    /// </summary>
    public SatInvoiceStatus StatusAfterCancellation { get; set; } = SatInvoiceStatus.Cancelled;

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

    public Task<StampResult> StampPaymentAsync(
        PaymentStampRequest request,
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
            var folio = $"SIM-P-{Interlocked.Increment(ref _folio):D6}";
            var result = StampResult.Stamped(uuid, folio, folio);
            _results[idempotencyKey] = result;
            _stampedPayments.Add(new SimulatedPayment(
                request.EmisorRfc,
                request.ReceptorRfc,
                request.Total,
                request.Documents.Select(document => document.InvoiceUuid).ToList(),
                DateTime.Now,
                result));
            return Task.FromResult(result);
        }
    }

    public Task<Result<StampResult?>> FindStampedPaymentAsync(
        PaymentLookupCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var candidates = _stampedPayments
                .Where(payment =>
                    string.Equals(payment.EmisorRfc, criteria.EmisorRfc, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(payment.ReceptorRfc, criteria.ReceptorRfc, StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs(payment.Total - criteria.Total) < 0.01m &&
                    payment.StampedAt >= criteria.From &&
                    payment.StampedAt <= criteria.To &&
                    criteria.PaidInvoiceUuids.All(uuid => payment.PaidInvoiceUuids.Contains(uuid, StringComparer.OrdinalIgnoreCase)))
                .ToList();

            if (candidates.Count > 1)
            {
                return Task.FromResult(Result<StampResult?>.Failure(
                    [new ValidationError("Timbrado", "Hay más de un complemento de pago con los mismos datos; no se puede verificar.")]));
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

    public Task<Result> SendEmailAsync(
        string providerInvoiceId,
        string email,
        CancellationToken cancellationToken = default)
    {
        if (!canSendEmail)
        {
            return Task.FromResult(Result.Failure(
                [new ValidationError("Correo", "El proveedor simulado no envía correo.")]));
        }

        lock (_gate)
        {
            _sentEmails.Add((email, providerInvoiceId));
        }

        return Task.FromResult(Result.Success());
    }

    public Task<CancellationProviderResult> CancelAsync(
        string providerInvoiceId,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default)
    {
        var acknowledgement = Convert.ToBase64String(Encoding.UTF8.GetBytes($"""
            <?xml version="1.0" encoding="utf-8"?>
            <AcuseCancelacion Uuid="{providerInvoiceId}" Motivo="{reasonCode}" />
            """));

        lock (_gate)
        {
            _cancellations[providerInvoiceId] = new SimulatedCancellation(
                providerInvoiceId,
                reasonCode,
                replacementUuid);
        }

        return Task.FromResult(CancellationProviderResult.Requested(
            acknowledgement,
            "El SAT recibió la solicitud de cancelación simulada."));
    }

    public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_cancellations.TryGetValue(providerInvoiceId, out var cancellation))
            {
                var status = StatusAfterCancellation;
                if (status == SatInvoiceStatus.Cancelled)
                {
                    return Task.FromResult(Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                        SatInvoiceStatus.Cancelled,
                        SatCancellationStatus.CancelledWithoutAcceptance,
                        "Cancelado sin aceptación",
                        "No cancelable")));
                }

                if (status == SatInvoiceStatus.Cancelling)
                {
                    return Task.FromResult(Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                        SatInvoiceStatus.Cancelling,
                        SatCancellationStatus.InProcess,
                        "En proceso",
                        "Cancelable con aceptación")));
                }

                return Task.FromResult(Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                    SatInvoiceStatus.Vigente,
                    SatCancellationStatus.Rejected,
                    "Solicitud rechazada",
                    CancellationReasonCatalog.RequiresReplacementUuid(cancellation.ReasonCode)
                        ? "Cancelable con aceptación"
                        : "Cancelable sin aceptación")));
            }

            return Task.FromResult(Result<InvoiceStatusSnapshot>.Success(new InvoiceStatusSnapshot(
                SatInvoiceStatus.Vigente,
                SatCancellationStatus.None,
                CancelableStatus: "Cancelable sin aceptación")));
        }
    }

    private sealed record SimulatedInvoice(
        string EmisorRfc,
        string ReceptorRfc,
        decimal Total,
        DateTime StampedAt,
        StampResult Result);

    private sealed record SimulatedPayment(
        string EmisorRfc,
        string ReceptorRfc,
        decimal Total,
        IReadOnlyList<string> PaidInvoiceUuids,
        DateTime StampedAt,
        StampResult Result);
}

public sealed record SimulatedCancellation(
    string ProviderInvoiceId,
    string ReasonCode,
    string? ReplacementUuid);
