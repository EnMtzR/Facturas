namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos que la aplicación entrega al Proveedor de timbrado para sellar una Factura.
/// </summary>
public sealed record StampRequest(
    string EmisorRfc,
    string EmisorLegalName,
    string EmisorRegimenFiscal,
    string EmisorExpeditionPostalCode,
    string EmisorSerie,
    string ReceptorRfc,
    string ReceptorLegalName,
    string ReceptorPostalCode,
    string ReceptorRegimenFiscal,
    string UsoCfdi,
    decimal Subtotal,
    decimal Taxes,
    decimal Total,
    IReadOnlyList<StampRequestConcept> Concepts,
    DateTime IssuedAt,
    string PaymentFormCode = "",
    string PaymentMethodCode = "",
    string PaymentConditions = "");

public sealed record StampRequestConcept(
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate,
    string Unit = "");
