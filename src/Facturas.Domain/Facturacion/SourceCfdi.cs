namespace Facturas.Domain.Facturacion;

/// <summary>
/// Contenido leído de un CFDI de origen: su UUID de Timbre Fiscal Digital —cuando lo trae— y
/// sus Conceptos. El UUID permite rastrear de qué CFDI salió cada Factura.
/// </summary>
public sealed record SourceCfdi(string? Uuid, IReadOnlyList<SourceConcept> Concepts);
