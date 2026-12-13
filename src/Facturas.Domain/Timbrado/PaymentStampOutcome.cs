using Facturas.Domain.Cobranza;

namespace Facturas.Domain.Timbrado;

public enum PaymentStampOutcomeStatus
{
    /// <summary>El Complemento quedó timbrado y registrado en el Pago.</summary>
    Stamped,

    /// <summary>El Proveedor de timbrado lo rechazó; el Pago se conserva sin bloqueo.</summary>
    Rejected,

    /// <summary>El resultado no se pudo confirmar; el Pago queda bloqueado.</summary>
    Uncertain,

    /// <summary>La operación no se ejecutó porque el Pago está bloqueado o ya tiene complemento.</summary>
    Blocked,
}

/// <summary>
/// Resultado de timbrar o verificar el Complemento de pago de un Pago. El mensaje ya está
/// redactado para mostrarse al usuario en español.
/// </summary>
public sealed record PaymentStampOutcome(
    PaymentStampOutcomeStatus Status,
    PaymentComplement? Complement,
    string Message);
