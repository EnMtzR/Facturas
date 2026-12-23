namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos que la aplicación entrega al Proveedor de timbrado para emitir el Complemento de pago
/// (CFDI tipo P) de un Pago. Es el cuerpo que se persiste en el Intento de timbrado.
/// </summary>
public sealed record PaymentStampRequest(
    string EmisorRfc,
    string EmisorLegalName,
    string EmisorRegimenFiscal,
    string EmisorExpeditionPostalCode,
    string EmisorSerie,
    string ReceptorRfc,
    string ReceptorLegalName,
    string ReceptorPostalCode,
    string ReceptorRegimenFiscal,
    string CurrencyCode,
    decimal Total,
    DateTime PaymentDate,
    string FormaPago,
    string OperationNumber,
    DateTime IssuedAt,
    IReadOnlyList<PaymentStampRequestDocument> Documents,
    string? Folio = null);

/// <summary>
/// Un documento relacionado del Complemento de pago: la Factura pagada, su parcialidad, saldos,
/// importe e IVA proporcional.
/// </summary>
public sealed record PaymentStampRequestDocument(
    string InvoiceUuid,
    string InvoiceSeries,
    string InvoiceFolio,
    string CurrencyCode,
    int Partiality,
    decimal PreviousBalance,
    decimal PaidAmount,
    decimal RemainingBalance,
    string TaxObjectCode,
    decimal TaxBase,
    decimal TaxRate);
