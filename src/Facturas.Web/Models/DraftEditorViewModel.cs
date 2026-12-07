using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;
using Facturas.Domain.Productos;

namespace Facturas.Web.Models;

public sealed class DraftEditorViewModel
{
    public required DraftInvoice Draft { get; init; }

    public required IReadOnlyList<Cliente> Clientes { get; init; }

    public required IReadOnlyList<Producto> Productos { get; init; }

    public string ProductSearch { get; init; } = string.Empty;

    public bool HasEmisor { get; init; }

    public DraftConceptFormModel NewConcept { get; init; } = new();
}
