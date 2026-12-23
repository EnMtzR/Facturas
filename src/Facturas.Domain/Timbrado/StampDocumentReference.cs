namespace Facturas.Domain.Timbrado;

/// <summary>
/// Datos que identifican a un documento timbrado ante un Proveedor de timbrado concreto. Cada
/// proveedor usa su propia referencia (el UUID en Factura Digital; el identificador interno en
/// Fiscalapi) y la consulta de estado exige además los RFC y el total del CFDI.
/// </summary>
public sealed record StampDocumentReference(
    string ProviderName,
    string ProviderInvoiceId,
    string Uuid,
    string EmisorRfc,
    string ReceptorRfc,
    decimal Total);
