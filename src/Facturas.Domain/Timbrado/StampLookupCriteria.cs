namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos con los que se busca una Factura ya timbrada cuando la llave de idempotencia
/// ya expiró. El RFC del Receptor y el rango de fechas acotan la búsqueda; el total
/// desambigua entre varias facturas del mismo Receptor.
/// </summary>
public sealed record StampLookupCriteria(
    string RecipientRfc,
    decimal Total,
    DateTime From,
    DateTime To);
