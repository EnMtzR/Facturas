namespace Facturas.Domain.Facturacion;

/// <summary>
/// Mensajes de timbrado y verificación. Se muestran tal cual al usuario, sin lenguaje técnico.
/// </summary>
public static class StampMessages
{
    public const string Stamped = "La factura se timbró correctamente.";

    public const string ResolvedFromLookup =
        "Se confirmó el timbrado: la factura ya está en el historial.";

    public const string Rejected =
        "El Proveedor de timbrado rechazó la factura. El borrador se conserva para corregirlo.";

    public const string Uncertain =
        "El resultado del timbrado quedó en duda: la factura pudo haberse timbrado y consumido un timbre. " +
        "El borrador quedó bloqueado para evitar una segunda factura. " +
        "Usa «Verificar resultado» para saber qué pasó; no emitas otra factura.";

    public const string Locked =
        "El resultado del timbrado de esta factura está en duda. " +
        "Verifica el resultado antes de editarla o de volver a timbrarla.";

    public const string NothingToVerify =
        "Esta factura no tiene un resultado incierto que verificar.";

    public const string PreviousRejectionRecovered =
        "El intento anterior fue rechazado: no hay una factura emitida. Ya puedes corregir el borrador y volver a timbrar.";

    public const string UncertainWithoutFolio =
        "El Proveedor de timbrado reportó un resultado incierto sin serie ni folio, así que no se " +
        "puede buscar ni reenviar con seguridad. El borrador sigue bloqueado: no emitas otra factura. " +
        "Anota la fecha y la hora y contacta a soporte de tu Proveedor de timbrado.";

    public const string VerificationNotFound =
        "No se pudo confirmar el timbrado y no se encontró una factura timbrada con los datos de este borrador. " +
        "El borrador sigue bloqueado: no emitas otra factura. Anota la fecha y la hora y contacta a soporte de tu Proveedor de timbrado.";

    public const string VerificationLookupFailed =
        "No se pudo consultar al Proveedor de timbrado para verificar el resultado. " +
        "El borrador sigue bloqueado: no emitas otra factura. Intenta verificar de nuevo más tarde.";

    public static string VerifiedRejected(string? providerDetail) =>
        "El Proveedor de timbrado confirmó que la factura no se timbró. Ya puedes corregir el borrador y volver a timbrar." +
        (string.IsNullOrWhiteSpace(providerDetail) ? string.Empty : $" Detalle del proveedor: {providerDetail}");

    public static string RejectionDetail(string? providerDetail) =>
        string.IsNullOrWhiteSpace(providerDetail) ? Rejected : providerDetail;
}
