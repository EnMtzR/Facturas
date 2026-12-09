using Facturas.Domain.Clientes;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// La Factura ya timbrada: guarda el UUID, el folio y una copia de los importes al momento del Timbrado.
/// </summary>
public sealed class IssuedInvoice
{
    public const int MaxPaymentConditionsLength = DraftInvoice.MaxPaymentConditionsLength;

    private readonly List<IssuedConcept> _concepts = [];

    public int Id { get; private set; }

    public string Uuid { get; private set; } = string.Empty;

    public string Folio { get; private set; } = string.Empty;

    /// <summary>
    /// Identificador de la Factura en el Proveedor de timbrado. Se necesita para descargar su XML y PDF.
    /// </summary>
    public string ProviderInvoiceId { get; private set; } = string.Empty;

    public DateTime IssuedAt { get; private set; }

    public int ClienteId { get; private set; }

    public string ClienteRfc { get; private set; } = string.Empty;

    public string ClienteLegalName { get; private set; } = string.Empty;

    public decimal Subtotal { get; private set; }

    public decimal Taxes { get; private set; }

    public decimal Total { get; private set; }

    public string UsoCfdi { get; private set; } = string.Empty;

    public string PaymentFormCode { get; private set; } = string.Empty;

    public string PaymentMethodCode { get; private set; } = string.Empty;

    public string PaymentConditions { get; private set; } = string.Empty;

    /// <summary>
    /// UUID del CFDI de origen del que nació la Factura. Queda nulo cuando la Factura se capturó
    /// a mano o cuando su CFDI de origen no traía Timbre Fiscal Digital.
    /// </summary>
    public string? OriginCfdiUuid { get; private set; }

    /// <summary>Copia de los Conceptos tal como se timbraron, con sus importes e impuestos.</summary>
    public IReadOnlyList<IssuedConcept> Concepts => _concepts;

    /// <summary>
    /// Estado del último Envío por correo. No afecta la validez fiscal de la Factura.
    /// </summary>
    public EmailStatus EmailStatus { get; private set; } = EmailStatus.NotSent;

    /// <summary>Correo del Cliente al que se intentó enviar la Factura.</summary>
    public string? EmailRecipient { get; private set; }

    /// <summary>Motivo del fallo del último Envío por correo, en español.</summary>
    public string? EmailFailureReason { get; private set; }

    public DateTime? EmailSentAt { get; private set; }

    private IssuedInvoice()
    {
    }

    /// <summary>
    /// Crea la Factura emitida a partir del borrador y del resultado del Timbrado.
    /// Falla si el borrador no está listo o si el timbrado no fue exitoso.
    /// </summary>
    public static Result<IssuedInvoice> Create(
        DraftInvoice draft,
        Cliente cliente,
        StampResult stamp,
        DateTime issuedAt)
    {
        var errors = draft.GetStampBlockers().ToList();

        if (draft.ClienteId is int draftClienteId && cliente.Id != 0 && draftClienteId != cliente.Id)
        {
            errors.Add(new(nameof(DraftInvoice.ClienteId), "El Cliente no coincide con el del borrador."));
        }

        if (stamp.Status != StampStatus.Stamped || string.IsNullOrWhiteSpace(stamp.Uuid) || string.IsNullOrWhiteSpace(stamp.Folio))
        {
            errors.Add(new("Timbrado", "El timbrado no fue exitoso."));
        }

        errors.AddRange(ValidateRequest(draft, cliente));

        if (errors.Count > 0)
        {
            return Result<IssuedInvoice>.Failure(errors);
        }

        var invoice = new IssuedInvoice
        {
            Uuid = stamp.Uuid!.Trim(),
            Folio = stamp.Folio!.Trim(),
            ProviderInvoiceId = stamp.ProviderInvoiceId?.Trim() ?? string.Empty,
            IssuedAt = issuedAt,
            ClienteId = draft.ClienteId!.Value,
            ClienteRfc = cliente.Rfc,
            ClienteLegalName = cliente.LegalName,
            Subtotal = draft.Subtotal,
            Taxes = draft.Taxes,
            Total = draft.Total,
            OriginCfdiUuid = draft.OriginCfdiUuid,
            UsoCfdi = draft.UsoCfdi,
            PaymentFormCode = draft.PaymentFormCode,
            PaymentMethodCode = draft.PaymentMethodCode,
            PaymentConditions = draft.PaymentConditions,
        };

        invoice._concepts.AddRange(draft.Concepts.Select(IssuedConcept.Snapshot));

        return Result<IssuedInvoice>.Success(invoice);
    }

    /// <summary>
    /// La Factura conserva los datos fiscales que se timbraron. Si el Cliente o el borrador
    /// cambian después del envío, no se registra una Factura con datos que no corresponden.
    /// </summary>
    private static IReadOnlyList<ValidationError> ValidateRequest(DraftInvoice draft, Cliente cliente)
    {
        var errors = new List<ValidationError>();
        var use = string.IsNullOrWhiteSpace(cliente.UsoCfdi) ? draft.UsoCfdi : cliente.UsoCfdi;

        if (!string.Equals(draft.UsoCfdi, use, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new(nameof(DraftInvoice.UsoCfdi), "El uso de CFDI del borrador no coincide con el del Cliente."));
        }

        return errors;
    }

    /// <summary>
    /// Registra que el Proveedor de timbrado aceptó el Envío por correo.
    /// </summary>
    public void MarkEmailSent(string recipient, DateTime sentAt)
    {
        EmailStatus = EmailStatus.Sent;
        EmailRecipient = recipient;
        EmailFailureReason = null;
        EmailSentAt = sentAt;
    }

    /// <summary>
    /// Registra que el Envío por correo falló, con el motivo tal como lo devolvió el proveedor.
    /// </summary>
    public void MarkEmailFailed(string recipient, string reason)
    {
        EmailStatus = EmailStatus.Failed;
        EmailRecipient = recipient;
        EmailFailureReason = reason;
        EmailSentAt = null;
    }
}
