namespace Facturas.Domain.Facturacion;

/// <summary>
/// Una clave de catálogo del SAT con la descripción que se muestra al usuario.
/// </summary>
public sealed record SatCatalogItem(string Code, string Description);
