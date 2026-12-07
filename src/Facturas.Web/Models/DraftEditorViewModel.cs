using Facturas.Domain.Clientes;
using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

public sealed class DraftEditorViewModel
{
    public required DraftInvoice Draft { get; init; }

    public required IReadOnlyList<Cliente> Clientes { get; init; }

    public Cliente? SelectedCliente { get; init; }

    public bool HasEmisor { get; init; }

    public DraftLineFormModel NewLine { get; init; } = new();
}
