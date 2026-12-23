namespace Facturas.Domain.Cobranza;

/// <summary>
/// Mensajes del Pago y su Complemento de pago. Se muestran tal cual al usuario en español.
/// </summary>
public static class PaymentMessages
{
    public const string ActiveComplementExists =
        "Este Pago ya tiene un complemento de pago vigente. Cancélalo antes de editar el Pago o emitir otro.";

    public const string Locked =
        "El resultado del timbrado de este complemento de pago está en duda. " +
        "Verifica el resultado antes de editar el Pago o de volver a timbrarlo.";

    public const string Stamped = "El complemento de pago se timbró correctamente.";

    public const string ResolvedFromLookup =
        "Se confirmó el timbrado: el complemento de pago ya está en el Historial.";

    public const string Rejected =
        "El Proveedor de timbrado rechazó el complemento de pago. El Pago se conserva para corregirlo.";

    public const string Uncertain =
        "El resultado del timbrado del complemento quedó en duda: pudo haberse timbrado y consumido un timbre. " +
        "El Pago quedó bloqueado para evitar un segundo complemento. " +
        "Usa «Verificar resultado» para saber qué pasó; no emitas otro complemento.";

    public const string NothingToVerify =
        "Este Pago no tiene un resultado incierto que verificar.";

    public const string PreviousRejectionRecovered =
        "El intento anterior fue rechazado: no hay un complemento emitido. " +
        "Ya puedes corregir el Pago y volver a timbrar.";

    public const string UncertainWithoutFolio =
        "El Proveedor de timbrado reportó un resultado incierto sin serie ni folio, así que no se " +
        "puede buscar ni reenviar con seguridad. El Pago sigue bloqueado: no emitas otro complemento. " +
        "Anota la fecha y la hora y contacta a soporte de tu Proveedor de timbrado.";

    public const string VerificationNotFound =
        "No se pudo confirmar el timbrado y no se encontró un complemento de pago con los datos de este Pago. " +
        "El Pago sigue bloqueado: no emitas otro complemento. Anota la fecha y la hora y contacta a soporte de tu Proveedor de timbrado.";

    public const string VerificationLookupFailed =
        "No se pudo consultar al Proveedor de timbrado para verificar el resultado. " +
        "El Pago sigue bloqueado: no emitas otro complemento. Intenta verificar de nuevo más tarde.";

    public const string Deleted = "El Pago se eliminó.";

    public const string MissingComplement =
        "Este Pago no tiene un complemento de pago vigente.";

    public const string MissingComplementForEmail =
        "Este Pago no tiene un complemento de pago vigente al que enviar correo.";

    public const string ComplementCancelled =
        "El complemento de pago está cancelado. El saldo insoluto volvió a las Facturas y el Pago puede reemitirse.";

    public const string ComplementCancelledEmail =
        "Un complemento de pago cancelado ya no se puede enviar por correo.";

    public const string ComplementNotSupported =
        "El Proveedor de timbrado no permite enviar correo desde el sistema. " +
        "Descarga el XML y el PDF del complemento para entregarlo por tu cuenta.";

    public const string ComplementAlreadyCancelled =
        "El complemento de pago ya está cancelado.";

    public const string ComplementAlreadyInProgress =
        "La cancelación de este complemento de pago ya está en trámite. Consulta su estado para confirmarla.";

    public const string ComplementMissingProviderInvoiceId =
        "Este complemento de pago no tiene identificador del Proveedor de timbrado; no se puede cancelar.";

    public const string ComplementMissingProviderInvoiceIdForStatus =
        "Este complemento de pago no tiene identificador del Proveedor de timbrado; no se puede consultar su estado.";

    public const string ComplementProviderCannotQueryStatus =
        "El Proveedor de timbrado no puede consultar el estado del complemento de pago.";

    public const string ComplementStatusChecked =
        "Se consultó el estado del complemento de pago.";

    public const string ComplementCancellationRequested =
        "El SAT recibió la solicitud de cancelación del complemento de pago. " +
        "Consulta su estado para confirmarla.";

    public const string ComplementCancellationTransportFailure =
        "No se pudo confirmar la cancelación del complemento de pago: no hubo respuesta del " +
        "Proveedor de timbrado. Consulta su estado antes de volver a intentar.";

    public const string ComplementStatusTransportFailure =
        "No se pudo consultar el estado del complemento de pago: no hubo respuesta del Proveedor de timbrado.";

    public const string ComplementStatusUnavailable =
        "No se pudo consultar el estado del complemento de pago.";

    public static string VerifiedRejected(string? providerDetail) =>
        "El Proveedor de timbrado confirmó que el complemento de pago no se timbró. " +
        "Ya puedes corregir el Pago y volver a timbrar." +
        (string.IsNullOrWhiteSpace(providerDetail) ? string.Empty : $" Detalle del proveedor: {providerDetail}");

    public static string RejectionDetail(string? providerDetail) =>
        string.IsNullOrWhiteSpace(providerDetail) ? Rejected : providerDetail;

    public static string ComplementSent(string email) =>
        $"El complemento de pago se envió por correo a {email}.";

    public static string ComplementFailed(string? reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? "No se pudo enviar el complemento de pago por correo."
            : $"No se pudo enviar el complemento de pago por correo. {reason}";

    /// <summary>Mensaje que explica exactamente qué Pagos impiden cancelar la Factura.</summary>
    public static string CancellationBlockedByPayments(
        string folio,
        int payments,
        int activeComplements) =>
        $"No se puede cancelar la Factura {folio}: tiene {payments} Pago(s) registrado(s) y " +
        $"{activeComplements} con complemento de pago vigente. " +
        "Cancela primero los complementos vigentes y elimina los Pagos que ya no se vayan a usar.";
}
