namespace Facturas.Domain.Facturacion;

/// <summary>
/// Datos capturables de un <see cref="DraftConcept"/>, tal como llegan del formulario.
/// </summary>
public sealed record DraftConceptData(
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate = DraftConcept.DefaultTaxRate,
    string Unit = "");
