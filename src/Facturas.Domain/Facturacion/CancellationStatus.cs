using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Transición de estado que comparten la Factura y el Complemento de pago cuando el SAT
/// responde una consulta. El estado solo llega a Cancelada por esta vía.
/// </summary>
public static class CancellationStatus
{
    public static (InvoiceStatus Status, string? Message) Apply(
        InvoiceStatus currentStatus,
        string? currentMessage,
        InvoiceStatusSnapshot snapshot)
    {
        switch (snapshot.Status)
        {
            case SatInvoiceStatus.Cancelled:
                return (
                    InvoiceStatus.Cancelled,
                    FirstFilled(
                        snapshot.CancellationStatusText,
                        snapshot.Message,
                        CancellationMessages.Cancelled));

            case SatInvoiceStatus.Cancelling:
                return (
                    InvoiceStatus.CancellationInProgress,
                    FirstFilled(
                        snapshot.CancellationStatusText,
                        snapshot.Message,
                        CancellationMessages.InProgress));

            case SatInvoiceStatus.Vigente:
                return snapshot.CancellationState switch
                {
                    SatCancellationStatus.Rejected or SatCancellationStatus.Expired =>
                        (InvoiceStatus.CancellationRejected, RejectedMessage(currentStatus, currentMessage, snapshot)),
                    SatCancellationStatus.InProcess =>
                        (InvoiceStatus.CancellationInProgress, FirstFilled(
                            snapshot.CancellationStatusText,
                            snapshot.Message,
                            CancellationMessages.InProgress)),
                    SatCancellationStatus.None when currentStatus == InvoiceStatus.CancellationInProgress =>
                        (InvoiceStatus.Vigente, CancellationMessages.NotRequested),
                    SatCancellationStatus.None when currentStatus == InvoiceStatus.Vigente =>
                        (InvoiceStatus.Vigente, snapshot.Message),
                    SatCancellationStatus.Unknown when currentStatus == InvoiceStatus.Vigente =>
                        (InvoiceStatus.Vigente, snapshot.Message),
                    _ => (currentStatus, currentMessage),
                };

            default:
                return (currentStatus, currentMessage);
        }
    }

    private static string? RejectedMessage(
        InvoiceStatus currentStatus,
        string? currentMessage,
        InvoiceStatusSnapshot snapshot) =>
        currentStatus == InvoiceStatus.CancellationRejected && !string.IsNullOrWhiteSpace(currentMessage)
            ? currentMessage
            : FirstFilled(
                snapshot.CancellationStatusText,
                snapshot.Message,
                CancellationMessages.Rejected);

    private static string FirstFilled(string? first, string? second, string fallback) =>
        !string.IsNullOrWhiteSpace(first) ? first
        : !string.IsNullOrWhiteSpace(second) ? second
        : fallback;
}
