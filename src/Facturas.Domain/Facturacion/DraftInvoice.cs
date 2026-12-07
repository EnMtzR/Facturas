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

    public IReadOnlyList<DraftConcept> Concepts => _concepts;

    public decimal Subtotal => _concepts.Sum(line => line.Amount);

    public decimal Taxes => _concepts.Sum(line => line.Tax);

    public decimal Total => Subtotal + Taxes;

    private DraftInvoice()
    {
    }

    public static DraftInvoice Create(DateTime createdAt) => new() { CreatedAt = createdAt };

    /// <summary>
    /// Reconstruye un borrador ya persistido, conservando la identidad de sus partidas.
    /// </summary>
    public static DraftInvoice Restore(
        int id,
        int? clienteId,
        DateTime createdAt,
        IEnumerable<DraftConceptState> concepts)
    {
        var draft = new DraftInvoice
        {
            Id = id,
            ClienteId = clienteId,
            CreatedAt = createdAt,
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

        _concepts.Add(result.Value!);
        return result;
    }

    public IReadOnlyList<ValidationError> UpdateConcept(Guid conceptId, DraftConceptData data)
    {
        var concept = _concepts.FirstOrDefault(candidate => candidate.Id == conceptId);
        if (concept is null)
        {
            return [new("conceptId", "El Concepto ya no existe en el borrador.")];
        }

        return concept.Update(data);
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
