namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos que la aplicación entrega al Proveedor de timbrado para sellar una Factura.
/// </summary>
public sealed record StampRequest(
    string EmisorRfc,
    string ReceptorRfc,
    string ReceptorLegalName,
    string UsoCfdi,
    decimal Subtotal,
    decimal Taxes,
    decimal Total,
    IReadOnlyList<StampRequestLine> Lines);

public sealed record StampRequestLine(
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate);
