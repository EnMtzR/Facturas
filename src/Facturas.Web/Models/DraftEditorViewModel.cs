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

    public IReadOnlyList<UsoCfdiSat> UsoCfdiOptions { get; init; } = UsoCfdiCatalog.All;

    public IReadOnlyList<PaymentFormSat> PaymentFormOptions { get; init; } = PaymentFormCatalog.All;

    public IReadOnlyList<PaymentMethodSat> PaymentMethodOptions { get; init; } = PaymentMethodCatalog.All;

    /// <summary>
    /// El Cliente elegido define el uso de CFDI de la factura, así que el editor debe avisar
    /// cuando los dos no coinciden.
    /// </summary>
    public Cliente? SelectedCliente =>
        Draft.ClienteId is int clienteId
            ? Clientes.FirstOrDefault(cliente => cliente.Id == clienteId)
            : null;
}
