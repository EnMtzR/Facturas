using Facturas.Domain.Emisores;

namespace Facturas.Web.Models;

public sealed class HomeViewModel
{
    public Emisor? Emisor { get; init; }
}
