using Facturas.Domain.Clientes;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Conjunto editable de <see cref="DraftConcept"/> y datos fiscales antes del Timbrado.
/// Es la única puerta de entrada para emitir una Factura.
/// </summary>
public sealed class DraftInvoice
{
    private readonly List<DraftConcept> _concepts = [];

    public int Id { get; private set; }

    public int? ClienteId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// Origen del borrador. Solo los borradores de origen XML aceptan el Factor.
    /// </summary>
    public DraftOrigin Origin { get; private set; }

    /// <summary>
    /// Valor del Factor vigente al crear el borrador. Los cambios posteriores de la
    /// configuración solo aplican a borradores nuevos.
    /// </summary>
    public decimal? FactorValue { get; private set; }

    public bool IsFactorApplied { get; private set; }

    /// <summary>
    /// UUID del CFDI de origen del que nació el borrador. Queda nulo en la captura manual y en
    /// los CFDI sin Timbre Fiscal Digital; sirve para rastrear de dónde salió la Factura.
    /// </summary>
    public string? OriginCfdiUuid { get; private set; }

    /// <summary>
    /// Uso de CFDI de esta factura. Es propiedad del borrador, no del Cliente: se siembra desde
    /// el Cliente al asignarlo y después se edita libremente. Nulo cuando el borrador todavía no
    /// lo ha recibido de ningún Cliente.
    /// </summary>
    public string? UsoCfdi { get; private set; }

    /// <summary>Forma en que se paga esta factura (catálogo c_FormaPago).</summary>
    public string FormaPago { get; private set; } = FormaPagoCatalog.Efectivo;

    /// <summary>Método de pago de esta factura: PUE o PPD.</summary>
    public string MetodoPago { get; private set; } = MetodoPagoCatalog.Pue;

    /// <summary>Moneda en que se expresa esta factura.</summary>
    public string Moneda { get; private set; } = MonedaCatalog.Mxn;

    /// <summary>
    /// Tipo de cambio frente al peso. Con MXN siempre vale 1. Nulo cuando la moneda es
    /// distinta de MXN y el usuario todavía no lo ha capturado.
    /// </summary>
    public decimal? TipoCambio { get; private set; } = 1m;

    /// <summary>
    /// Un timbrado quedó en duda y nadie lo ha verificado. Mientras sea verdadero, el borrador
    /// no se puede editar ni volver a timbrar: la factura pudo haberse emitido ya.
    /// </summary>
    public bool IsStampUncertain { get; private set; }

    public bool IsFromCfdi => Origin == DraftOrigin.Cfdi;

    public IReadOnlyList<DraftConcept> Concepts => _concepts;

    public decimal Subtotal => _concepts.Sum(line => line.Amount);

    public decimal Taxes => _concepts.Sum(line => line.Tax);

    public decimal Total => Subtotal + Taxes;

    private DraftInvoice()
    {
    }

    public static DraftInvoice Create(
        DateTime createdAt,
        DraftOrigin origin = DraftOrigin.Manual,
        decimal? factorValue = null,
        string? originCfdiUuid = null) => new()
        {
            CreatedAt = createdAt,
            Origin = origin,
            FactorValue = factorValue,
            OriginCfdiUuid = NormalizeUuid(origin, originCfdiUuid),
        };

    /// <summary>
    /// Reconstruye un borrador ya persistido, conservando la identidad de sus partidas.
    /// </summary>
    public static DraftInvoice Restore(
        int id,
        int? clienteId,
        DateTime createdAt,
        DraftOrigin origin,
        decimal? factorValue,
        bool isFactorApplied,
        bool isStampUncertain,
        IEnumerable<DraftConceptState> concepts,
        string? originCfdiUuid = null,
        string? usoCfdi = null,
        string? formaPago = null,
        string? metodoPago = null,
        string? moneda = null,
        decimal? tipoCambio = null)
    {
        var normalizedMoneda = NormalizeCode(moneda, MonedaCatalog.Mxn);
        var draft = new DraftInvoice
        {
            Id = id,
            ClienteId = clienteId,
            CreatedAt = createdAt,
            Origin = origin,
            FactorValue = factorValue,
            IsFactorApplied = isFactorApplied,
            IsStampUncertain = isStampUncertain,
            OriginCfdiUuid = NormalizeUuid(origin, originCfdiUuid),
            UsoCfdi = NormalizeOptionalCode(usoCfdi),
            FormaPago = NormalizeCode(formaPago, FormaPagoCatalog.Efectivo),
            MetodoPago = NormalizeCode(metodoPago, MetodoPagoCatalog.Pue),
            Moneda = normalizedMoneda,
            TipoCambio = tipoCambio ?? (normalizedMoneda == MonedaCatalog.Mxn ? 1m : null),
        };

        draft._concepts.AddRange(concepts.Select(DraftConcept.Restore));
        return draft;
    }

    /// <summary>
    /// Un borrador de captura manual nunca guarda un CFDI de origen, aunque el llamador lo envíe.
    /// </summary>
    private static string? NormalizeUuid(DraftOrigin origin, string? uuid) =>
        origin == DraftOrigin.Cfdi && !string.IsNullOrWhiteSpace(uuid) ? uuid.Trim() : null;

    private static string NormalizeCode(string? code, string fallback)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length > 0 ? normalized : fallback;
    }

    private static string? NormalizeOptionalCode(string? code)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length > 0 ? normalized : null;
    }

    private static Result<DraftInvoice> Failure(string field, string message) =>
        Result<DraftInvoice>.Failure([new(field, message)]);

    private static Result<DraftInvoice> Locked() =>
        Failure(nameof(IsStampUncertain), StampMessages.Locked);

    public Result<DraftConcept> AddConcept(DraftConceptData data)
    {
        if (IsStampUncertain)
        {
            return Result<DraftConcept>.Failure([new(nameof(IsStampUncertain), StampMessages.Locked)]);
        }

        var result = DraftConcept.Create(data);
        if (!result.IsSuccess)
        {
            return result;
        }

        if (IsFactorApplied && FactorValue is decimal factor)
        {
            result.Value!.ApplyFactor(factor);
        }

        _concepts.Add(result.Value!);
        return result;
    }

    /// <summary>
    /// Aplica el Factor al valor unitario de todos los Conceptos del borrador. Una vez
    /// aplicado no se puede retirar: la única salida es recargar el CFDI de origen.
    /// </summary>
    public Result<DraftInvoice> ApplyFactor()
    {
        if (IsStampUncertain)
        {
            return Result<DraftInvoice>.Failure([new(nameof(IsStampUncertain), StampMessages.Locked)]);
        }

        if (!IsFromCfdi)
        {
            return Result<DraftInvoice>.Failure(
                [new(nameof(Origin), "El Factor solo aplica a borradores de origen XML.")]);
        }

        if (IsFactorApplied)
        {
            return Result<DraftInvoice>.Failure(
                [new(nameof(IsFactorApplied), "El Factor ya se aplicó a este borrador y no se puede deshacer.")]);
        }

        if (FactorValue is not decimal factor || factor <= 0m)
        {
            return Result<DraftInvoice>.Failure(
                [new(nameof(FactorValue), "Configura el valor del Factor antes de aplicarlo.")]);
        }

        foreach (var concept in _concepts)
        {
            concept.ApplyFactor(factor);
        }

        IsFactorApplied = true;
        return Result<DraftInvoice>.Success(this);
    }

    public IReadOnlyList<ValidationError> UpdateConcept(Guid conceptId, DraftConceptData data)
    {
        if (IsStampUncertain)
        {
            return [new(nameof(IsStampUncertain), StampMessages.Locked)];
        }

        var concept = _concepts.FirstOrDefault(candidate => candidate.Id == conceptId);
        if (concept is null)
        {
            return [new("conceptId", "El Concepto ya no existe en el borrador.")];
        }

        return concept.Update(data, keepOriginalUnitValue: IsFactorApplied);
    }

    public bool RemoveConcept(Guid conceptId)
    {
        if (IsStampUncertain)
        {
            return false;
        }

        var concept = _concepts.FirstOrDefault(candidate => candidate.Id == conceptId);
        return concept is not null && _concepts.Remove(concept);
    }

    public bool SetCliente(int clienteId, string usoCfdi)
    {
        if (IsStampUncertain)
        {
            return false;
        }

        ClienteId = clienteId;
        // Solo se siembra el Uso de CFDI. Los demás datos fiscales son de la operación y se
        // conservan aunque el Cliente cambie.
        UsoCfdi = NormalizeOptionalCode(usoCfdi);
        return true;
    }

    /// <summary>
    /// Siembra el Uso de CFDI en un borrador que se persistió sin él. No sobrescribe un valor
    /// que el borrador ya tenga: el borrador es un documento fiscal en progreso. También se usa
    /// al verificar un Intento anterior, cuando el borrador quedó bloqueado sin ese dato.
    /// </summary>
    public bool SeedUsoCfdi(string usoCfdi)
    {
        if (UsoCfdi is not null)
        {
            return false;
        }

        UsoCfdi = NormalizeOptionalCode(usoCfdi);
        return UsoCfdi is not null;
    }

    public Result<DraftInvoice> SetFormaPago(string code)
    {
        if (IsStampUncertain)
        {
            return Locked();
        }

        var normalized = NormalizeCode(code, string.Empty);
        if (ValidateFormaPago(MetodoPago, normalized) is ValidationError error)
        {
            return Result<DraftInvoice>.Failure([error]);
        }

        FormaPago = normalized;
        return Result<DraftInvoice>.Success(this);
    }

    /// <summary>
    /// PPD obliga a la forma de pago 99 (Por definir) por regla del SAT. Volver a PUE, cuando
    /// la forma venía fijada en 99, la regresa a 01 (Efectivo).
    /// </summary>
    public Result<DraftInvoice> SetMetodoPago(string code)
    {
        if (IsStampUncertain)
        {
            return Locked();
        }

        var normalized = NormalizeCode(code, string.Empty);
        if (ValidateMetodoPago(normalized) is ValidationError error)
        {
            return Result<DraftInvoice>.Failure([error]);
        }

        MetodoPago = normalized;
        if (normalized == MetodoPagoCatalog.Ppd)
        {
            FormaPago = FormaPagoCatalog.PorDefinir;
        }
        else if (FormaPago == FormaPagoCatalog.PorDefinir)
        {
            FormaPago = FormaPagoCatalog.Efectivo;
        }

        return Result<DraftInvoice>.Success(this);
    }

    public Result<DraftInvoice> SetUsoCfdi(string code)
    {
        if (IsStampUncertain)
        {
            return Locked();
        }

        var normalized = NormalizeOptionalCode(code);
        if (normalized is null || !UsoCfdiCatalog.Codes.Contains(normalized))
        {
            return Failure(nameof(UsoCfdi), "El uso de CFDI no es válido.");
        }

        UsoCfdi = normalized;
        return Result<DraftInvoice>.Success(this);
    }

    public Result<DraftInvoice> SetMoneda(string code)
    {
        if (IsStampUncertain)
        {
            return Locked();
        }

        var normalized = NormalizeCode(code, string.Empty);
        if (ValidateMoneda(normalized) is ValidationError error)
        {
            return Result<DraftInvoice>.Failure([error]);
        }

        if (normalized == MonedaCatalog.Mxn)
        {
            TipoCambio = 1m;
        }
        else if (normalized != Moneda)
        {
            // Un tipo de cambio de otra moneda no sirve para la nueva: hay que capturarlo.
            TipoCambio = null;
        }

        Moneda = normalized;
        return Result<DraftInvoice>.Success(this);
    }

    public Result<DraftInvoice> SetTipoCambio(decimal value)
    {
        if (IsStampUncertain)
        {
            return Locked();
        }

        if (ValidateTipoCambio(Moneda, value) is ValidationError error)
        {
            return Result<DraftInvoice>.Failure([error]);
        }

        TipoCambio = value;
        return Result<DraftInvoice>.Success(this);
    }

    /// <summary>
    /// Bloquea el borrador cuando el timbrado pudo haber ocurrido pero no se pudo confirmar.
    /// La única salida es verificar el resultado.
    /// </summary>
    public void MarkStampUncertain() => IsStampUncertain = true;

    /// <summary>
    /// Se llama solo cuando la verificación confirmó que no hay una factura emitida pendiente,
    /// o cuando la Factura se recuperó y se registró en el historial.
    /// </summary>
    public void ClearStampUncertain() => IsStampUncertain = false;

    /// <summary>
    /// Devuelve lo que falta para poder timbrar, con el nombre del dato que falta.
    /// </summary>
    public IReadOnlyList<ValidationError> GetStampBlockers()
    {
        var errors = new List<ValidationError>();

        if (IsStampUncertain)
        {
            errors.Add(new(nameof(IsStampUncertain), StampMessages.Locked));
        }

        if (ClienteId is null)
        {
            errors.Add(new(nameof(ClienteId), "Selecciona un Cliente antes de timbrar."));
        }
        else if (UsoCfdi is null || !UsoCfdiCatalog.Codes.Contains(UsoCfdi))
        {
            errors.Add(new(nameof(UsoCfdi), "Selecciona un Uso de CFDI antes de timbrar."));
        }

        if (_concepts.Count == 0)
        {
            errors.Add(new(nameof(Concepts), "Agrega al menos un Concepto antes de timbrar."));
        }

        errors.AddRange(ValidateOperationData());

        return errors;
    }

    /// <summary>
    /// Valida los datos fiscales de la operación que no dependen del Cliente.
    /// </summary>
    private IEnumerable<ValidationError> ValidateOperationData()
    {
        if (ValidateMetodoPago(MetodoPago) is ValidationError metodoError)
        {
            yield return metodoError;
        }

        if (ValidateFormaPago(MetodoPago, FormaPago) is ValidationError formaError)
        {
            yield return formaError;
        }

        if (ValidateMoneda(Moneda) is ValidationError monedaError)
        {
            yield return monedaError;
        }
        else if (ValidateTipoCambio(Moneda, TipoCambio) is ValidationError tipoCambioError)
        {
            yield return tipoCambioError;
        }
    }

    private static ValidationError? ValidateMetodoPago(string metodoPago) =>
        MetodoPagoCatalog.Codes.Contains(metodoPago)
            ? null
            : new(nameof(MetodoPago), "El método de pago no es válido.");

    private static ValidationError? ValidateFormaPago(string metodoPago, string formaPago)
    {
        if (!FormaPagoCatalog.Codes.Contains(formaPago))
        {
            return new(nameof(FormaPago), "La forma de pago no es válida.");
        }

        if (metodoPago == MetodoPagoCatalog.Ppd && formaPago != FormaPagoCatalog.PorDefinir)
        {
            return new(
                nameof(FormaPago),
                "Con método de pago PPD la forma de pago debe ser 99 (Por definir).");
        }

        return null;
    }

    private static ValidationError? ValidateMoneda(string moneda) =>
        MonedaCatalog.Codes.Contains(moneda)
            ? null
            : new(nameof(Moneda), "La moneda no es válida.");

    private static ValidationError? ValidateTipoCambio(string moneda, decimal? tipoCambio)
    {
        if (moneda == MonedaCatalog.Mxn)
        {
            return tipoCambio == 1m
                ? null
                : new(nameof(TipoCambio), "Con moneda MXN el tipo de cambio debe ser 1.");
        }

        if (tipoCambio is not decimal rate)
        {
            return new(nameof(TipoCambio), "Captura el tipo de cambio antes de timbrar.");
        }

        if (rate <= 0m)
        {
            return new(nameof(TipoCambio), "El tipo de cambio debe ser mayor que cero.");
        }

        if (decimal.Round(rate, 6) != rate)
        {
            return new(nameof(TipoCambio), "El tipo de cambio no debe tener más de 6 decimales.");
        }

        return null;
    }
}
