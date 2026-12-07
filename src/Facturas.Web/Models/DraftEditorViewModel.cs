using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

public sealed class DraftEditorViewModel
{
    public required DraftInvoice Draft { get; init; }

    public required IReadOnlyList<Cliente> Clientes { get; init; }

    public bool HasEmisor { get; init; }

    public DraftConceptFormModel NewConcept { get; init; } = new();
}
