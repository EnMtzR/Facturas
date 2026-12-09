namespace Facturas.Domain.Facturacion;

/// <summary>
/// Conjunto editable de <see cref="DraftConcept"/> y datos fiscales antes del Timbrado.
/// Es la única puerta de entrada para emitir una Factura.
/// </summary>
public sealed class DraftInvoice
{
    public const int MaxPaymentConditionsLength = 1000;

    /// <summary>Uso de CFDI con el que nace un borrador mientras no se elija el Cliente.</summary>
    public const string DefaultUsoCfdi = "G03";

    private readonly List<DraftConcept> _concepts = [];

    public int Id { get; private set; }

    public int? ClienteId { get; private set; }

    /// <summary>
    /// Uso de CFDI de esta factura concreta. Nace con el del Cliente, pero se puede cambiar sin
    /// tocar el catálogo; una vez elegido a mano, cambiar de Cliente ya no lo reemplaza.
    /// </summary>
    public string UsoCfdi { get; private set; } = string.Empty;

    /// <summary>
    /// Forma de pago (catálogo c_FormaPago del SAT). Arranca en efectivo para que el flujo
    /// de factura de contado no genere datos fiscales nuevos.
    /// </summary>
    public string PaymentFormCode { get; private set; } = PaymentFormCatalog.Cash;

    /// <summary>
    /// Método de pago (catálogo c_MetodoPago del SAT). Arranca en pago en una sola exhibición.
    /// </summary>
    public string PaymentMethodCode { get; private set; } = PaymentMethodCatalog.PaidInFull;

    /// <summary>
    /// Condiciones de pago en texto libre. Obligatorias cuando la forma es «99» o el método es PPD.
    /// </summary>
    public string PaymentConditions { get; private set; } = string.Empty;

    /// <summary>
    /// El usuario eligió el Uso de CFDI a mano: cambiar de Cliente ya no lo reemplaza.
    /// </summary>
    public bool IsUsoCfdiChosen => _usoCfdiChosen;

    private bool _usoCfdiChosen;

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
        string? originCfdiUuid = null,
        string? useCfdi = null) => new()
        {
            CreatedAt = createdAt,
            Origin = origin,
            FactorValue = factorValue,
            OriginCfdiUuid = NormalizeUuid(origin, originCfdiUuid),
            UsoCfdi = NormalizeCode(useCfdi) is { Length: > 0 } use ? use : DefaultUsoCfdi,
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
        string? useCfdi = null,
        string? paymentFormCode = null,
        string? paymentMethodCode = null,
        string? paymentConditions = null,
        bool isUsoCfdiChosen = false)
    {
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
            UsoCfdi = NormalizeCode(useCfdi),
            PaymentFormCode = NormalizeCode(paymentFormCode) is { Length: > 0 } form
                ? form
                : PaymentFormCatalog.Cash,
            PaymentMethodCode = NormalizeCode(paymentMethodCode) is { Length: > 0 } method
                ? method
                : PaymentMethodCatalog.PaidInFull,
            PaymentConditions = (paymentConditions ?? string.Empty).Trim(),
            _usoCfdiChosen = isUsoCfdiChosen,
        };

        draft._concepts.AddRange(concepts.Select(DraftConcept.Restore));
        return draft;
    }

    /// <summary>
    /// Un borrador de captura manual nunca guarda un CFDI de origen, aunque el llamador lo envíe.
    /// </summary>
    private static string? NormalizeUuid(DraftOrigin origin, string? uuid) =>
        origin == DraftOrigin.Cfdi && !string.IsNullOrWhiteSpace(uuid) ? uuid.Trim() : null;

    private static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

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

    public bool SetCliente(int clienteId, string? usoCfdi = null)
    {
        if (IsStampUncertain)
        {
            return false;
        }

        ClienteId = clienteId;

        // El uso de CFDI del Cliente solo precarga el borrador; una vez elegido a mano, se respeta.
        var defaultUso = NormalizeCode(usoCfdi);
        if (!_usoCfdiChosen && defaultUso.Length > 0)
        {
            UsoCfdi = defaultUso;
        }

        return true;
    }

    /// <summary>
    /// Aplica los datos fiscales de la operación después de validar las combinaciones que el
    /// SAT rechaza. Si algo es inválido, el borrador conserva sus valores anteriores.
    /// </summary>
    public Result UpdatePaymentDetails(
        string? useCfdi,
        string? paymentFormCode,
        string? paymentMethodCode,
        string? paymentConditions)
    {
        if (IsStampUncertain)
        {
            return Result.Failure([new(nameof(IsStampUncertain), StampMessages.Locked)]);
        }

        var use = NormalizeCode(useCfdi);
        var form = NormalizeCode(paymentFormCode);
        var method = NormalizeCode(paymentMethodCode);
        var conditions = (paymentConditions ?? string.Empty).Trim();
        var errors = ValidatePaymentDetails(use, form, method, conditions);
        if (errors.Count > 0)
        {
            return Result.Failure(errors);
        }

        UsoCfdi = use;
        PaymentFormCode = form;
        PaymentMethodCode = method;
        PaymentConditions = conditions;

        // Se registra el uso de CFDI elegido desde el editor para no perderlo al cambiar de Cliente.
        _usoCfdiChosen = use.Length > 0;
        return Result.Success();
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

        if (_concepts.Count == 0)
        {
            errors.Add(new(nameof(Concepts), "Agrega al menos un Concepto antes de timbrar."));
        }

        errors.AddRange(ValidatePaymentDetails(UsoCfdi, PaymentFormCode, PaymentMethodCode, PaymentConditions));

        return errors;
    }

    /// <summary>
    /// Reglas del SAT para los datos fiscales de la operación. Devuelve un error por campo en
    /// español; una combinación inválida no se puede guardar ni timbrar.
    /// </summary>
    private static IReadOnlyList<ValidationError> ValidatePaymentDetails(
        string use,
        string form,
        string method,
        string conditions)
    {
        var errors = new List<ValidationError>();

        if (use.Length == 0)
        {
            errors.Add(new(nameof(UsoCfdi), "El uso de CFDI es obligatorio."));
        }
        else if (!Clientes.UsoCfdiCatalog.Codes.Contains(use))
        {
            errors.Add(new(nameof(UsoCfdi), "El uso de CFDI no es válido."));
        }

        if (form.Length == 0)
        {
            errors.Add(new(nameof(PaymentFormCode), "La forma de pago es obligatoria."));
        }
        else if (!PaymentFormCatalog.Codes.Contains(form))
        {
            errors.Add(new(nameof(PaymentFormCode), "La forma de pago no es válida."));
        }

        if (method.Length == 0)
        {
            errors.Add(new(nameof(PaymentMethodCode), "El método de pago es obligatorio."));
        }
        else if (!PaymentMethodCatalog.Codes.Contains(method))
        {
            errors.Add(new(nameof(PaymentMethodCode), "El método de pago no es válido."));
        }

        if (conditions.Length > MaxPaymentConditionsLength)
        {
            errors.Add(new(
                nameof(PaymentConditions),
                $"Las Condiciones de pago no deben exceder {MaxPaymentConditionsLength} caracteres."));
        }

        // Las reglas de combinación solo tienen sentido cuando forma y método son válidos.
        if (PaymentFormCatalog.Codes.Contains(form) &&
            PaymentMethodCatalog.Codes.Contains(method) &&
            !PaymentFormCatalog.AppliesTo(form, method))
        {
            var formText = $"{form} — {PaymentFormCatalog.All.First(f => f.Code == form).Description}";
            errors.Add(new(
                nameof(PaymentFormCode),
                $"La forma de pago «{formText}» no aplica cuando el método de pago es «{method}». " +
                "Usa una forma de pago aplicable o cambia el método de pago."));
        }

        if (conditions.Length == 0)
        {
            if (form == PaymentFormCatalog.Undefined)
            {
                errors.Add(new(
                    nameof(PaymentConditions),
                    "La forma de pago «99 — Por definir» exige capturar las Condiciones de pago."));
            }
            else if (PaymentMethodCatalog.RequiresPaymentConditions(method))
            {
                errors.Add(new(
                    nameof(PaymentConditions),
                    "El método de pago «PPD — Pago en parcialidades o diferido» exige capturar las Condiciones de pago."));
            }
        }

        return errors;
    }
}
