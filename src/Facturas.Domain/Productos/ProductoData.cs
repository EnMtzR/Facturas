namespace Facturas.Domain.Productos;

/// <summary>
/// Datos capturables del <see cref="Producto"/>, tal como llegan del formulario.
/// </summary>
public sealed record ProductoData(
    string Sku,
    string ProductSatKey,
    string UnitKey,
    string Description,
    string Unit);
