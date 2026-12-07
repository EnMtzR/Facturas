namespace Facturas.Domain.Facturacion;

/// <summary>
/// Estado persistido de un <see cref="DraftConcept"/>, con su identidad ya asignada.
/// </summary>
public sealed record DraftConceptState(
    Guid Id,
    string ProductSatKey,
    string UnitKey,
    string Description,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate,
    string Unit = "",
    decimal OriginalUnitValue = 0m);
