using Facturas.Domain.Facturacion;

namespace Facturas.Web.Models;

/// <summary>
/// Vista de un Borrador de factura bloqueado por un resultado incierto. Solo se puede
/// consultar su contenido y pedir la verificación.
/// </summary>
public sealed class UncertainDraftViewModel
{
    public required DraftInvoice Draft { get; init; }
}
