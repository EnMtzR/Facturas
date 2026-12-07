namespace Facturas.Domain.Facturacion;

/// <summary>
/// Conjunto editable de <see cref="DraftLine"/> y datos fiscales antes del Timbrado.
/// Es la única puerta de entrada para emitir una Factura.
/// </summary>
public sealed class DraftInvoice
{
    private readonly List<DraftLine> _lines = [];

    public int Id { get; private set; }

    public int? ClienteId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public IReadOnlyList<DraftLine> Lines => _lines;

    public decimal Subtotal => _lines.Sum(line => line.Amount);

    public decimal Taxes => _lines.Sum(line => line.Tax);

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
        IEnumerable<DraftLineState> lines)
    {
        var draft = new DraftInvoice
        {
            Id = id,
            ClienteId = clienteId,
            CreatedAt = createdAt,
        };

        draft._lines.AddRange(lines.Select(DraftLine.Restore));
        return draft;
    }

    public Result<DraftLine> AddLine(DraftLineData data)
    {
        var result = DraftLine.Create(data);
        if (!result.IsSuccess)
        {
            return result;
        }

        _lines.Add(result.Value!);
        return result;
    }

    public IReadOnlyList<ValidationError> UpdateLine(Guid lineId, DraftLineData data)
    {
        var line = _lines.FirstOrDefault(candidate => candidate.Id == lineId);
        if (line is null)
        {
            return [new("LineId", "El Concepto ya no existe en el borrador.")];
        }

        return line.Update(data);
    }

    public bool RemoveLine(Guid lineId)
    {
        var line = _lines.FirstOrDefault(candidate => candidate.Id == lineId);
        return line is not null && _lines.Remove(line);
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

        if (_lines.Count == 0)
        {
            errors.Add(new(nameof(Lines), "Agrega al menos un Concepto antes de timbrar."));
        }

        return errors;
    }
}
