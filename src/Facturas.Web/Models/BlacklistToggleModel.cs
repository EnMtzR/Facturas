namespace Facturas.Web.Models;

/// <summary>
/// Datos que necesita el control para marcar o desmarcar un Producto en lista negra.
/// </summary>
public sealed record BlacklistToggleModel(int ProductoId, bool IsBlacklisted);
