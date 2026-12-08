using Facturas.Domain.Clientes;
using Facturas.Domain.Timbrado;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// La Factura ya timbrada: guarda el UUID, el folio y una copia de los importes al momento del Timbrado.
/// </summary>
public sealed class IssuedInvoice
{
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

        if (errors.Count > 0)
        {
            return Result<IssuedInvoice>.Failure(errors);
        }

        return Result<IssuedInvoice>.Success(new IssuedInvoice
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
        });
    }
}
