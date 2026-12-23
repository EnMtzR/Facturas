using Facturas.Domain.Clientes;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// La Factura ya timbrada: guarda el UUID, el folio y una copia de los importes al momento del Timbrado.
/// </summary>
public sealed class IssuedInvoice : ICancellableCfdi
{
    private readonly List<IssuedConcept> _concepts = [];

    public int Id { get; private set; }

    public string Uuid { get; private set; } = string.Empty;

    public string Folio { get; private set; } = string.Empty;

    /// <summary>Serie del Emisor con la que se timbró la Factura.</summary>
    public string Series { get; private set; } = string.Empty;

    /// <summary>
    /// Identificador de la Factura en el Proveedor de timbrado. Se necesita para descargar su XML y PDF.
    /// </summary>
    public string ProviderInvoiceId { get; private set; } = string.Empty;

    /// <summary>Nombre canónico del Proveedor de timbrado que emitió la Factura.</summary>
    public string ProviderName { get; private set; } = StampProviderNames.Default;

    /// <summary>Copia del RFC del Emisor con el que se timbró la Factura.</summary>
    public string EmisorRfc { get; private set; } = string.Empty;

    /// <summary>Copia del XML timbrado cuando el proveedor no permite descargarlo después.</summary>
    public byte[]? XmlContent { get; private set; }

    /// <summary>Copia del PDF cuando el proveedor no permite descargarlo después.</summary>
    public byte[]? PdfContent { get; private set; }

    public DateTime IssuedAt { get; private set; }

    public int ClienteId { get; private set; }

    public string ClienteRfc { get; private set; } = string.Empty;

    public string ClienteLegalName { get; private set; } = string.Empty;

    /// <summary>Uso de CFDI con el que se timbró la Factura.</summary>
    public string UsoCfdi { get; private set; } = string.Empty;

    /// <summary>Forma de pago con la que se timbró la Factura (catálogo c_FormaPago).</summary>
    public string FormaPago { get; private set; } = string.Empty;

    /// <summary>Método de pago con el que se timbró la Factura: PUE o PPD.</summary>
    public string MetodoPago { get; private set; } = string.Empty;

    /// <summary>Moneda con la que se timbró la Factura.</summary>
    public string Moneda { get; private set; } = string.Empty;

    /// <summary>Tipo de cambio con el que se timbró la Factura. Con MXN vale 1.</summary>
    public decimal TipoCambio { get; private set; } = 1m;

    public decimal Subtotal { get; private set; }

    public decimal Taxes { get; private set; }

    public decimal Total { get; private set; }

    /// <summary>
    /// UUID del CFDI de origen del que nació la Factura. Queda nulo cuando la Factura se capturó
    /// a mano o cuando su CFDI de origen no traía Timbre Fiscal Digital.
    /// </summary>
    public string? OriginCfdiUuid { get; private set; }

    /// <summary>Copia de los Conceptos tal como se timbraron, con sus importes e impuestos.</summary>
    public IReadOnlyList<IssuedConcept> Concepts => _concepts;

    /// <summary>
    /// Estado de la Factura frente al SAT. Solo una consulta de estado la deja Cancelada.
    /// </summary>
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Vigente;

    /// <summary>Motivo de cancelación del catálogo c_MotivoCancelacion.</summary>
    public string? CancellationReason { get; private set; }

    /// <summary>UUID de la Factura que sustituye a esta. Solo se guarda con el motivo 01.</summary>
    public string? ReplacementUuid { get; private set; }

    /// <summary>Fecha de la última solicitud de cancelación.</summary>
    public DateTime? CancellationRequestedAt { get; private set; }

    /// <summary>Último mensaje del Proveedor de timbrado o del SAT sobre la cancelación.</summary>
    public string? CancellationMessage { get; private set; }

    /// <summary>
    /// Acuse de cancelación del SAT en Base64. Se guarda porque la consulta de estado no lo
    /// vuelve a entregar.
    /// </summary>
    public string? CancellationAcknowledgement { get; private set; }

    /// <summary>
    /// Cancelabilidad que reportó el SAT en la última consulta. No es parte del estado; una
    /// Factura cancelada conserva el valor que tenía.
    /// </summary>
    public string? CancelableStatus { get; private set; }

    /// <summary>Fecha de la última consulta de estado al SAT.</summary>
    public DateTime? StatusCheckedAt { get; private set; }

    /// <summary>
    /// Estado del último Envío por correo. No afecta la validez fiscal de la Factura.
    /// </summary>
    public EmailStatus EmailStatus { get; private set; } = EmailStatus.NotSent;

    /// <summary>Correo del Cliente al que se intentó enviar la Factura.</summary>
    public string? EmailRecipient { get; private set; }

    /// <summary>Motivo del fallo del último Envío por correo, en español.</summary>
    public string? EmailFailureReason { get; private set; }

    public DateTime? EmailSentAt { get; private set; }

    /// <summary>
    /// Tasa de IVA única de la Factura, o nula cuando no lleva impuestos, mezcla tasas o no
    /// conserva el detalle de sus Conceptos.
    /// </summary>
    public decimal? TaxRate
    {
        get
        {
            var rates = _concepts
                .Select(concept => concept.TaxRate)
                .Distinct()
                .ToList();

            return rates.Count == 1 ? rates[0] : null;
        }
    }

    public bool HasTaxes => Taxes > 0m;

    /// <summary>
    /// La Factura admite un Pago: es PPD, no está cancelada y no tiene una cancelación en
    /// trámite. Un rechazo de cancelación la deja vigente y sí admite pago.
    /// </summary>
    public bool CanBePaid =>
        !IsCancelled &&
        MetodoPago == MetodoPagoCatalog.Ppd &&
        Status is InvoiceStatus.Vigente or InvoiceStatus.CancellationRejected;

    /// <summary>
    /// La Factura mezcla tasas de IVA distintas; el complemento de pago todavía no sabe
    /// desglosarlas y no se puede emitir.
    /// </summary>
    public bool HasMixedTaxRates => HasTaxes && TaxRate is null;

    /// <summary>La Factura acepta una nueva solicitud de cancelación.</summary>
    public bool CanBeCancelled =>
        InvoiceStatusCatalog.CanBeCancelled(Status) && !string.IsNullOrWhiteSpace(ProviderInvoiceId);

    public bool IsCancelled => Status == InvoiceStatus.Cancelled;

    public bool HasCancellationAcknowledgement =>
        !string.IsNullOrWhiteSpace(CancellationAcknowledgement);

    public string ReceptorRfc => ClienteRfc;

    public StampDocumentReference ToStampReference() =>
        new(ProviderName, ProviderInvoiceId, Uuid, EmisorRfc, ReceptorRfc, Total);

    public bool HasStoredXml => XmlContent is { Length: > 0 };

    public bool HasStoredPdf => PdfContent is { Length: > 0 };

    /// <summary>Asigna el identificador que generó la persistencia. Solo lo usa el adaptador de datos.</summary>
    public void AssignId(int id) => Id = id;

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
        DateTime issuedAt,
        string? series = null,
        string? providerName = null,
        string? emisorRfc = null)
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

        if (errors.Count > 0)
        {
            return Result<IssuedInvoice>.Failure(errors);
        }

        var invoice = new IssuedInvoice
        {
            Uuid = stamp.Uuid!.Trim(),
            Folio = stamp.Folio!.Trim(),
            Series = series?.Trim() ?? string.Empty,
            ProviderInvoiceId = stamp.ProviderInvoiceId?.Trim() ?? string.Empty,
            ProviderName = StampProviderNames.Normalize(providerName) ?? StampProviderNames.Default,
            EmisorRfc = emisorRfc?.Trim() ?? string.Empty,
            XmlContent = stamp.XmlFile?.Content,
            PdfContent = stamp.PdfFile?.Content,
            IssuedAt = issuedAt,
            ClienteId = draft.ClienteId!.Value,
            ClienteRfc = cliente.Rfc,
            ClienteLegalName = cliente.LegalName,
            UsoCfdi = draft.UsoCfdi!,
            FormaPago = draft.FormaPago,
            MetodoPago = draft.MetodoPago,
            Moneda = draft.Moneda,
            TipoCambio = draft.TipoCambio!.Value,
            Subtotal = draft.Subtotal,
            Taxes = draft.Taxes,
            Total = draft.Total,
            OriginCfdiUuid = draft.OriginCfdiUuid,
        };

        invoice._concepts.AddRange(draft.Concepts.Select(IssuedConcept.Snapshot));

        return Result<IssuedInvoice>.Success(invoice);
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

    /// <summary>
    /// Registra que el SAT recibió la solicitud de cancelación. No la marca cancelada: eso solo
    /// ocurre al consultar el estado.
    /// </summary>
    public void MarkCancellationRequested(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message)
    {
        Status = InvoiceStatus.CancellationInProgress;
        SetCancellationRequest(reason, replacementUuid, requestedAt, acknowledgementBase64, message);
    }

    /// <summary>
    /// Registra que el SAT rechazó la cancelación. La Factura sigue vigente y puede reintentarse.
    /// </summary>
    public void MarkCancellationRejected(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message)
    {
        Status = InvoiceStatus.CancellationRejected;
        SetCancellationRequest(reason, replacementUuid, requestedAt, acknowledgementBase64, message);
    }

    /// <summary>
    /// Aplica el estado que reportó el SAT. Solo esta vía deja la Factura Cancelada. Una consulta
    /// sin una solicitud conocida no borra un rechazo previo ni su mensaje.
    /// </summary>
    public void ApplyStatus(InvoiceStatusSnapshot snapshot, DateTime checkedAt)
    {
        StatusCheckedAt = checkedAt;
        CancelableStatus = snapshot.CancelableStatus;

        var applied = CancellationStatus.Apply(Status, CancellationMessage, snapshot);
        Status = applied.Status;
        CancellationMessage = applied.Message;
    }

    private void SetCancellationRequest(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message)
    {
        CancellationReason = reason;
        ReplacementUuid = replacementUuid;
        CancellationRequestedAt = requestedAt;
        CancellationAcknowledgement = acknowledgementBase64;
        CancellationMessage = message;
    }
}
