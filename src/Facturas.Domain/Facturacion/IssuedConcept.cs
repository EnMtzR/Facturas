using Facturas.Domain.Common;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Copia inmutable de un Concepto al momento del Timbrado. La Factura conserva sus importes e
/// impuestos aunque el catálogo de Productos o las reglas de cálculo cambien después.
/// </summary>
public sealed class IssuedConcept
{
    public int Id { get; private set; }

    /// <summary>Orden del Concepto dentro de la Factura.</summary>
    public int Position { get; private set; }

    public string ProductSatKey { get; private set; } = string.Empty;

    public string UnitKey { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitValue { get; private set; }

    public decimal TaxRate { get; private set; }

    /// <summary>Importe tal como se timbró: cantidad por valor unitario.</summary>
    public decimal Amount { get; private set; }

    /// <summary>Impuestos tal como se timbraron: importe por tasa.</summary>
    public decimal Tax { get; private set; }

    private IssuedConcept()
    {
    }

    internal static IssuedConcept Snapshot(DraftConcept concept, int position) => new()
    {
        Position = position,
        ProductSatKey = concept.ProductSatKey,
        UnitKey = concept.UnitKey,
        Description = concept.Description,
        Unit = concept.Unit,
        Quantity = concept.Quantity,
        UnitValue = concept.UnitValue,
        TaxRate = concept.TaxRate,
        Amount = concept.Amount,
        Tax = concept.Tax,
    };

    /// <summary>
    /// Total de la partida: importe más impuestos, con el redondeo monetario del sistema.
    /// </summary>
    public decimal Total => Money.Round(Amount + Tax);
}
