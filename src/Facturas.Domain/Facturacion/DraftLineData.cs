namespace Facturas.Domain.Facturacion;

/// <summary>
/// Datos capturables de un <see cref="DraftLine"/>, tal como llegan del formulario.
/// </summary>
public sealed record DraftLineData(
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate = DraftLine.DefaultTaxRate);
