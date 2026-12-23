namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos con los que se busca una Factura ya timbrada cuando la llave de idempotencia
/// ya expiró. El RFC del Emisor y del Receptor, el total y los Conceptos acotan la
/// búsqueda; el rango de fechas la limita al momento del Intento de timbrado. La serie, el
/// folio, el UUID y el proveedor permiten la recuperación tras un 5034 de Factura Digital.
/// </summary>
public sealed record StampLookupCriteria(
    string EmisorRfc,
    string ReceptorRfc,
    decimal Total,
    IReadOnlyList<StampRequestConcept> Concepts,
    DateTime From,
    DateTime To,
    string? Series = null,
    string? Folio = null,
    string? Uuid = null,
    string? ProviderName = null);
