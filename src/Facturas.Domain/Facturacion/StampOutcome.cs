namespace Facturas.Domain.Facturacion;

public enum StampOutcomeStatus
{
    /// <summary>La Factura quedó timbrada y registrada.</summary>
    Stamped,

    /// <summary>El Proveedor de timbrado la rechazó; el borrador se conserva sin bloqueo.</summary>
    Rejected,

    /// <summary>El resultado no se pudo confirmar; el borrador queda bloqueado.</summary>
    Uncertain,

    /// <summary>La operación no se ejecutó porque el borrador está bloqueado o no hay nada que verificar.</summary>
    Blocked,
}

/// <summary>
/// Resultado de timbrar o verificar un borrador. El mensaje ya está redactado para mostrarse
/// al usuario en español.
/// </summary>
public sealed record StampOutcome(
    StampOutcomeStatus Status,
    IssuedInvoice? Invoice,
    string Message);
