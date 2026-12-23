using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Cobranza;

/// <summary>
/// El Pago: una sola transferencia que cubre una o varias Facturas PPD del mismo Cliente.
/// Es el agregado; sus Complementos de pago son uno por emisión y sus documentos relacionados
/// guardan la parcialidad, los saldos y la base de IVA de cada Factura.
/// </summary>
public sealed class Payment
{
    public const int MaxOperationNumberLength = 100;

    private readonly List<PaymentDocument> _documents = [];
    private readonly List<PaymentComplement> _complements = [];

    public int Id { get; private set; }

    public int ClienteId { get; private set; }

    public string ClienteRfc { get; private set; } = string.Empty;

    public string ClienteLegalName { get; private set; } = string.Empty;

    public DateTime PaymentDate { get; private set; }

    public string FormaPago { get; private set; } = FormaPagoCatalog.Transferencia;

    public string Moneda { get; private set; } = MonedaCatalog.Mxn;

    /// <summary>Importe total de la transferencia que cubre el Pago.</summary>
    public decimal Total { get; private set; }

    /// <summary>Número de operación, referencia o clave de rastreo de la transferencia.</summary>
    public string OperationNumber { get; private set; } = string.Empty;

    /// <summary>
    /// El timbrado del Complemento quedó en duda y nadie lo verificó. Mientras sea verdadero,
    /// el Pago no se edita ni se vuelve a timbrar.
    /// </summary>
    public bool IsStampUncertain { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public IReadOnlyList<PaymentDocument> Documents => _documents;

    /// <summary>Complementos emitidos, incluidos los cancelados. El último es el más reciente.</summary>
    public IReadOnlyList<PaymentComplement> Complements => _complements;

    /// <summary>Complemento que sigue amparando el Pago. Nulo si nunca se timbró o si se canceló.</summary>
    public PaymentComplement? ActiveComplement =>
        _complements.LastOrDefault(complement => complement.IsActive);

    public PaymentComplement? LatestComplement => _complements.LastOrDefault();

    public PaymentStatus Status => ActiveComplement is not null
        ? PaymentStatus.WithComplement
        : _complements.Count > 0
            ? PaymentStatus.ComplementCancelled
            : PaymentStatus.WithoutComplement;

    /// <summary>El Pago se puede editar, borrar o reemitir mientras no tenga complemento vigente.</summary>
    public bool CanEdit => !IsStampUncertain && ActiveComplement is null;

    public bool CanDelete => CanEdit;

    public bool CanStamp => CanEdit;

    /// <summary>El Pago cubre la Factura indicada con al menos un documento relacionado.</summary>
    public bool Covers(int issuedInvoiceId) =>
        _documents.Any(document => document.IssuedInvoiceId == issuedInvoiceId);

    /// <summary>Asigna el identificador que generó la persistencia. Solo lo usa el adaptador de datos.</summary>
    public void AssignId(int id) => Id = id;

    private Payment()
    {
    }

    public static Result<Payment> Create(
        Cliente cliente,
        DateTime paymentDate,
        string? formaPago,
        string? moneda,
        decimal total,
        string? operationNumber,
        DateTime createdAt)
    {
        var payment = new Payment
        {
            ClienteId = cliente.Id,
            ClienteRfc = cliente.Rfc,
            ClienteLegalName = cliente.LegalName,
            CreatedAt = createdAt,
        };

        var errors = payment.ValidateHeader(paymentDate, formaPago, moneda, total, operationNumber);
        if (errors.Count > 0)
        {
            return Result<Payment>.Failure(errors);
        }

        payment.PaymentDate = paymentDate;
        payment.FormaPago = Normalize(formaPago);
        payment.Moneda = Normalize(moneda);
        payment.Total = total;
        payment.OperationNumber = Normalize(operationNumber);
        return Result<Payment>.Success(payment);
    }

    public static Payment Restore(
        int id,
        int clienteId,
        string clienteRfc,
        string clienteLegalName,
        DateTime paymentDate,
        string formaPago,
        string moneda,
        decimal total,
        string operationNumber,
        bool isStampUncertain,
        DateTime createdAt,
        IEnumerable<PaymentDocument> documents,
        IEnumerable<PaymentComplement> complements)
    {
        var payment = new Payment
        {
            Id = id,
            ClienteId = clienteId,
            ClienteRfc = clienteRfc,
            ClienteLegalName = clienteLegalName,
            PaymentDate = paymentDate,
            FormaPago = Normalize(formaPago, FormaPagoCatalog.Transferencia),
            Moneda = Normalize(moneda, MonedaCatalog.Mxn),
            Total = total,
            OperationNumber = operationNumber,
            IsStampUncertain = isStampUncertain,
            CreatedAt = createdAt,
        };

        payment._documents.AddRange(documents.OrderBy(document => document.Position).ThenBy(document => document.Id));
        payment._complements.AddRange(complements.OrderBy(complement => complement.Id));
        return payment;
    }

    /// <summary>
    /// Actualiza los datos del Pago. Si cambia la moneda, las Facturas ya relacionadas deben
    /// compartirla; de lo contrario hay que retirarlas primero.
    /// </summary>
    public Result<Payment> UpdateHeader(
        DateTime paymentDate,
        string? formaPago,
        string? moneda,
        decimal total,
        string? operationNumber)
    {
        if (!CanEdit)
        {
            return Locked();
        }

        var errors = ValidateHeader(paymentDate, formaPago, moneda, total, operationNumber).ToList();
        var normalizedMoneda = Normalize(moneda, MonedaCatalog.Mxn);
        if (_documents.Any(document => !string.Equals(document.InvoiceCurrency, normalizedMoneda, StringComparison.Ordinal)))
        {
            errors.Add(new(
                nameof(Moneda),
                "La moneda del Pago no coincide con la de las Facturas relacionadas. " +
                "Quita esas Facturas antes de cambiarla."));
        }

        var normalizedOperationNumber = Normalize(operationNumber);

        if (errors.Count > 0)
        {
            return Result<Payment>.Failure(errors);
        }

        PaymentDate = paymentDate;
        FormaPago = Normalize(formaPago);
        Moneda = normalizedMoneda;
        Total = total;
        OperationNumber = normalizedOperationNumber;
        return Result<Payment>.Success(this);
    }

    public Result<PaymentDocument> AddDocument(
        IssuedInvoice invoice,
        string invoiceSeries,
        int partiality,
        decimal previousBalance,
        decimal paidAmount,
        decimal remainingBalance,
        decimal taxBase)
    {
        if (!CanEdit)
        {
            return Result<PaymentDocument>.Failure([LockedError()]);
        }

        if (_documents.Any(document => document.IssuedInvoiceId == invoice.Id))
        {
            return Result<PaymentDocument>.Failure(
                [new(nameof(invoice), $"La Factura {invoice.Folio} ya está relacionada con este Pago.")]);
        }

        if (!string.Equals(invoice.Moneda, Moneda, StringComparison.Ordinal))
        {
            return Result<PaymentDocument>.Failure(
                [new(
                    nameof(invoice),
                    $"La Factura {invoice.Folio} está en {invoice.Moneda} y el Pago en {Moneda}; " +
                    "todas las Facturas de un Pago deben compartir la moneda.")]);
        }

        if (invoice.ClienteId != ClienteId)
        {
            return Result<PaymentDocument>.Failure(
                [new(
                    nameof(invoice),
                    $"La Factura {invoice.Folio} no pertenece al Cliente de este Pago.")]);
        }

        var document = PaymentDocument.Create(
            _documents.Count,
            invoice,
            invoiceSeries,
            partiality,
            previousBalance,
            paidAmount,
            remainingBalance,
            taxBase);

        if (!document.IsSuccess)
        {
            return document;
        }

        _documents.Add(document.Value!);
        return document;
    }

    public Result<Payment> ClearDocuments()
    {
        if (!CanEdit)
        {
            return Locked();
        }

        _documents.Clear();
        return Result<Payment>.Success(this);
    }

    /// <summary>
    /// Registra el Complemento timbrado. Si el mismo UUID ya está guardado no se duplica:
    /// la verificación de un intento a medias puede llegar dos veces.
    /// </summary>
    public Result<PaymentComplement> MarkComplementStamped(
        string uuid,
        string folio,
        string? providerInvoiceId,
        DateTime stampedAt,
        string? providerName = null,
        string? emisorRfc = null,
        string? receptorRfc = null,
        byte[]? xmlContent = null,
        byte[]? pdfContent = null)
    {
        var existing = _complements.FirstOrDefault(complement =>
            string.Equals(complement.Uuid, uuid, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return Result<PaymentComplement>.Success(existing);
        }

        if (ActiveComplement is not null)
        {
            return Result<PaymentComplement>.Failure(
                [new(nameof(ActiveComplement), PaymentMessages.ActiveComplementExists)]);
        }

        var stamp = StampResult.Stamped(uuid, folio, providerInvoiceId);
        stamp = stamp with
        {
            XmlFile = xmlContent is { Length: > 0 }
                ? new StampFile(xmlContent, $"{uuid}.xml", "application/xml")
                : null,
            PdfFile = pdfContent is { Length: > 0 }
                ? new StampFile(pdfContent, $"{uuid}.pdf", "application/pdf")
                : null,
        };
        var complement = PaymentComplement.Create(
            stamp,
            stampedAt,
            providerName,
            emisorRfc,
            receptorRfc);
        _complements.Add(complement);
        IsStampUncertain = false;
        return Result<PaymentComplement>.Success(complement);
    }

    public PaymentComplement? CurrentComplement => ActiveComplement ?? LatestComplement;

    public void ApplyComplementStatus(InvoiceStatusSnapshot snapshot, DateTime checkedAt) =>
        CurrentComplement?.ApplyStatus(snapshot, checkedAt);

    public void MarkComplementCancellationRequested(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message) =>
        CurrentComplement?.MarkCancellationRequested(
            reason,
            replacementUuid,
            requestedAt,
            acknowledgementBase64,
            message);

    public void MarkComplementCancellationRejected(
        string reason,
        string? replacementUuid,
        DateTime requestedAt,
        string? acknowledgementBase64,
        string message) =>
        CurrentComplement?.MarkCancellationRejected(
            reason,
            replacementUuid,
            requestedAt,
            acknowledgementBase64,
            message);

    public void MarkComplementEmailSent(string recipient, DateTime sentAt) =>
        CurrentComplement?.MarkEmailSent(recipient, sentAt);

    public void MarkComplementEmailFailed(string recipient, string reason) =>
        CurrentComplement?.MarkEmailFailed(recipient, reason);

    public void MarkStampUncertain() => IsStampUncertain = true;

    public void ClearStampUncertain() => IsStampUncertain = false;

    /// <summary>
    /// Devuelve todo lo que impide emitir el Complemento, con el nombre del dato que falta.
    /// </summary>
    public IReadOnlyList<ValidationError> GetStampBlockers(
        Cliente? cliente,
        IReadOnlyCollection<IssuedInvoice> invoices,
        PaymentLedger ledger)
    {
        var errors = new List<ValidationError>();

        if (IsStampUncertain)
        {
            errors.Add(new(nameof(IsStampUncertain), PaymentMessages.Locked));
        }

        if (ActiveComplement is not null)
        {
            errors.Add(new(nameof(ActiveComplement), PaymentMessages.ActiveComplementExists));
        }

        if (cliente is null)
        {
            errors.Add(new(nameof(ClienteId), "El Cliente del Pago ya no existe."));
        }

        errors.AddRange(ValidateHeader(PaymentDate, FormaPago, Moneda, Total, OperationNumber));

        if (_documents.Count == 0)
        {
            errors.Add(new(nameof(Documents), "Agrega al menos una Factura al Pago antes de emitir su complemento."));
        }

        var paidSum = _documents.Sum(document => document.PaidAmount);
        if (decimal.Round(paidSum, PaymentDocument.MaxDecimals) != decimal.Round(Total, PaymentDocument.MaxDecimals))
        {
            errors.Add(new(
                nameof(Total),
                $"La suma de los importes pagados ({paidSum:0.######}) no coincide con el total del Pago " +
                $"({Total:0.######}). Ajusta los importes para poder emitir el complemento."));
        }

        foreach (var document in _documents)
        {
            var invoice = invoices.FirstOrDefault(candidate => candidate.Id == document.IssuedInvoiceId);
            if (invoice is null)
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La Factura {document.InvoiceFolio} del Pago ya no existe."));
                continue;
            }

            if (!string.Equals(invoice.Uuid, document.InvoiceUuid, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La Factura {document.InvoiceFolio} cambió de UUID; retírala del Pago y vuelve a agregarla."));
            }

            if (invoice.MetodoPago != MetodoPagoCatalog.Ppd)
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La Factura {invoice.Folio} no es PPD; solo las Facturas PPD llevan complemento de pago."));
            }

            if (invoice.Status is not (InvoiceStatus.Vigente or InvoiceStatus.CancellationRejected))
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La Factura {invoice.Folio} no está vigente y no puede pagarse."));
            }

            if (cliente is not null &&
                !string.Equals(invoice.ClienteRfc, cliente.Rfc, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(new(
                    nameof(Documents),
                    $"El RFC de la Factura {invoice.Folio} ({invoice.ClienteRfc}) no coincide con el RFC " +
                    $"vigente del Cliente ({cliente.Rfc}). Primero sustituye la Factura."));
            }

            if (!string.Equals(invoice.Moneda, Moneda, StringComparison.Ordinal))
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La Factura {invoice.Folio} está en {invoice.Moneda} y el Pago en {Moneda}."));
            }

            var remaining = ledger.RemainingBalance(invoice);
            if (remaining <= 0m)
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La Factura {invoice.Folio} ya no tiene saldo insoluto."));
            }
            else if (document.PreviousBalance > decimal.Round(remaining, PaymentDocument.MaxDecimals))
            {
                errors.Add(new(
                    nameof(Documents),
                    $"El saldo anterior de la Factura {invoice.Folio} no puede ser mayor que su saldo " +
                    $"insoluto vigente ({remaining:0.######})."));
            }

            var expectedPartiality = ledger.NextPartiality(invoice.Id);
            if (document.Partiality != expectedPartiality)
            {
                errors.Add(new(
                    nameof(Documents),
                    $"La parcialidad de la Factura {invoice.Folio} debe ser {expectedPartiality}."));
            }
        }

        return errors;
    }

    private IReadOnlyList<ValidationError> ValidateHeader(
        DateTime paymentDate,
        string? formaPago,
        string? moneda,
        decimal total,
        string? operationNumber)
    {
        var errors = new List<ValidationError>();

        if (paymentDate == default)
        {
            errors.Add(new(nameof(PaymentDate), "Captura la fecha del pago."));
        }

        var normalizedFormaPago = Normalize(formaPago);
        if (!FormaPagoCatalog.PaymentCodes.Contains(normalizedFormaPago))
        {
            errors.Add(new(
                nameof(FormaPago),
                "Selecciona la forma de pago. La clave 99 (Por definir) solo aplica a la Factura PPD."));
        }

        var normalizedMoneda = Normalize(moneda);
        if (!MonedaCatalog.Codes.Contains(normalizedMoneda))
        {
            errors.Add(new(nameof(Moneda), "La moneda del Pago no es válida."));
        }

        if (total <= 0m)
        {
            errors.Add(new(nameof(Total), "El total del Pago debe ser mayor que cero."));
        }

        if (decimal.Round(total, PaymentDocument.MaxDecimals) != total)
        {
            errors.Add(new(
                nameof(Total),
                $"El total del Pago no debe tener más de {PaymentDocument.MaxDecimals} decimales."));
        }

        var normalizedOperationNumber = Normalize(operationNumber);
        if (normalizedOperationNumber.Length == 0)
        {
            errors.Add(new(nameof(OperationNumber), "Captura el número de operación del pago."));
        }
        else if (normalizedOperationNumber.Length > MaxOperationNumberLength)
        {
            errors.Add(new(
                nameof(OperationNumber),
                $"El número de operación no debe tener más de {MaxOperationNumberLength} caracteres."));
        }

        return errors;
    }

    private static Result<Payment> Locked() =>
        Result<Payment>.Failure([LockedError()]);

    private static ValidationError LockedError() =>
        new(
            nameof(CanEdit),
            "Este Pago tiene un complemento de pago vigente o un resultado incierto: " +
            "no se puede editar ni volver a timbrar.");

    private static string Normalize(string? value, string fallback = "")
    {
        var normalized = (value ?? string.Empty).Trim();
        return normalized.Length > 0 ? normalized : fallback;
    }
}
