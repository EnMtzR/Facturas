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
        decimal? factorValue = null) => new()
        {
            CreatedAt = createdAt,
            Origin = origin,
            FactorValue = factorValue,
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
        IEnumerable<DraftConceptState> concepts)
    {
        var draft = new DraftInvoice
        {
            Id = id,
            ClienteId = clienteId,
            CreatedAt = createdAt,
            Origin = origin,
            FactorValue = factorValue,
            IsFactorApplied = isFactorApplied,
        };

        draft._concepts.AddRange(concepts.Select(DraftConcept.Restore));
        return draft;
    }

    public Result<DraftConcept> AddConcept(DraftConceptData data)
    {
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
        var concept = _concepts.FirstOrDefault(candidate => candidate.Id == conceptId);
        if (concept is null)
        {
            return [new("conceptId", "El Concepto ya no existe en el borrador.")];
        }

        return concept.Update(data, keepOriginalUnitValue: IsFactorApplied);
    }

    public bool RemoveConcept(Guid conceptId)
    {
        var concept = _concepts.FirstOrDefault(candidate => candidate.Id == conceptId);
        return concept is not null && _concepts.Remove(concept);
    }

    public void SetCliente(int clienteId) => ClienteId = clienteId;

    /// <summary>
    /// Devuelve lo que falta para poder timbrar, con el nombre del dato que falta.
    /// </summary>
    public IReadOnlyList<ValidationError> GetStampBlockers()
    {
        var errors = new List<ValidationError>();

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
