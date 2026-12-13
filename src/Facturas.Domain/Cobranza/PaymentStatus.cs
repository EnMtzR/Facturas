namespace Facturas.Domain.Cobranza;

/// <summary>
/// Situación de un Pago frente a su Complemento de pago. Un Pago sin complemento vigente
/// puede editarse, borrarse o reemitirse.
/// </summary>
public enum PaymentStatus
{
    /// <summary>El Pago existe, pero su Complemento de pago todavía no se timbra.</summary>
    WithoutComplement = 0,

    /// <summary>El Pago está amparado por un Complemento de pago vigente.</summary>
    WithComplement = 1,

    /// <summary>El Complemento de pago se canceló y el Pago puede reemitirse.</summary>
    ComplementCancelled = 2,
}

public static class PaymentStatusCatalog
{
    public static string Describe(PaymentStatus status) => status switch
    {
        PaymentStatus.WithComplement => "Con complemento",
        PaymentStatus.ComplementCancelled => "Complemento cancelado",
        _ => "Sin complemento",
    };
}
