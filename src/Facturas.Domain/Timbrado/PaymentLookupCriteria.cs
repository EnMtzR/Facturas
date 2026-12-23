namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos con los que se busca un Complemento de pago ya timbrado cuando la llave de
/// idempotencia expiró. El total es el importe del Pago y los UUID son los de las Facturas
/// relacionadas, que acotan la búsqueda a ese cobro.
/// </summary>
public sealed record PaymentLookupCriteria(
    string EmisorRfc,
    string ReceptorRfc,
    decimal Total,
    IReadOnlyList<string> PaidInvoiceUuids,
    DateTime From,
    DateTime To,
    string? Series = null,
    string? Folio = null,
    string? ProviderName = null);
