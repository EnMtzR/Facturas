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
        string? originCfdiUuid = null)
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
        };

        draft._concepts.AddRange(concepts.Select(DraftConcept.Restore));
        return draft;
    }

    /// <summary>
    /// Un borrador de captura manual nunca guarda un CFDI de origen, aunque el llamador lo envíe.
    /// </summary>
    private static string? NormalizeUuid(DraftOrigin origin, string? uuid) =>
        origin == DraftOrigin.Cfdi && !string.IsNullOrWhiteSpace(uuid) ? uuid.Trim() : null;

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

    public bool SetCliente(int clienteId)
    {
        if (IsStampUncertain)
        {
            return false;
        }

        ClienteId = clienteId;
        return true;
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

        return errors;
    }
}
