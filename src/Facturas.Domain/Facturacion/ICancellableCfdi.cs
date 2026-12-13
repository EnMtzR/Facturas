using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Un CFDI timbrado que se puede cancelar: una Factura o un Complemento de pago. Expone solo lo
/// que el flujo de Cancelación necesita para que ambos documentos compartan las mismas reglas.
/// </summary>
public interface ICancellableCfdi
{
    string ProviderInvoiceId { get; }

    InvoiceStatus Status { get; }

    bool IsCancelled { get; }

    void MarkCancellationRequested(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message);

    void MarkCancellationRejected(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message);

    void ApplyStatus(InvoiceStatusSnapshot snapshot, DateTime checkedAt);
}
