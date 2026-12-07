using Facturas.Domain.Facturacion;

namespace Facturas.Web.Facturacion;

/// <summary>
/// Resultado de cargar un CFDI de origen: el Borrador de factura creado y los Conceptos
/// que no entraron por corresponder a Productos en Lista negra.
/// </summary>
public sealed record CfdiImportResult(
    DraftInvoice Draft,
    IReadOnlyList<RetiredConcept> RetiredConcepts);

/// <summary>
/// Concepto del CFDI de origen retirado por Lista negra, con el SKU y la descripción
/// necesarios para informar a la persona qué se dejó fuera.
/// </summary>
public sealed record RetiredConcept(string Sku, string Description);
