using System.Globalization;
using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Historial de Facturas: las emitidas y las que quedaron con Timbrado en duda, ya filtradas.
/// </summary>
public sealed class InvoiceHistoryViewModel
{
    public required IReadOnlyList<InvoiceHistoryEntry> Entries { get; init; }

    public required IReadOnlyList<Cliente> Clientes { get; init; }

    public required InvoiceHistoryFilter Filter { get; init; }

    /// <summary>Facturas que se pueden elegir como sustituta con el motivo 01.</summary>
    public required IReadOnlyList<IssuedInvoice> CancellationCandidates { get; init; }

    public bool HasFilters => Filter.HasFilters;

    public InvoiceHistoryDocumentFilter Type => Filter.Type;

    public string FromText => Filter.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    public string ToText => Filter.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
}
