using Facturas.Domain.Productos;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Concepto leído de un CFDI de origen, ya con la identidad del Producto resuelta
/// según ADR-0001. Es la entrada para crear los Conceptos del Borrador.
/// </summary>
public sealed record SourceConcept(
    string Sku,
    string ProductSatKey,
    string UnitKey,
    string Description,
    string Unit,
    decimal Quantity,
    decimal UnitValue,
    decimal TaxRate)
{
    public ProductoData ToProductoData() =>
        new(Sku, ProductSatKey, UnitKey, Description, Unit);

    public DraftConceptData ToDraftConceptData() =>
        new(ProductSatKey, UnitKey, Description, Quantity, UnitValue, TaxRate, Unit);
}
