namespace Facturas.Domain.Facturacion;

/// <summary>
/// Estado persistido de un <see cref="DraftLine"/>, con su identidad ya asignada.
/// </summary>
public sealed record DraftLineState(
    Guid Id,
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate);
