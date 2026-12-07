namespace Facturas.Domain.Productos;

/// <summary>
/// Un artículo del catálogo, identificado por su SKU, con sus datos fiscales.
/// Es la fuente para elegir Conceptos en la captura manual.
/// </summary>
public sealed class Producto
{
    public const int MaxSkuLength = 100;

    public const int ProductSatKeyLength = 8;

    public const int MaxUnitKeyLength = 20;

    public const int MaxDescriptionLength = 1000;

    public const int MaxUnitLength = 100;

    public int Id { get; private set; }

    public string Sku { get; private set; } = string.Empty;

    public string ProductSatKey { get; private set; } = string.Empty;

    public string UnitKey { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    /// <summary>
    /// Un Producto en lista negra no se factura nunca, ni desde el catálogo ni desde un CFDI de origen.
    /// </summary>
    public bool IsBlacklisted { get; private set; }

    private Producto()
    {
    }

    /// <summary>
    /// Normaliza el SKU: sin espacios en los extremos, en mayúsculas y sin espacios dobles.
    /// </summary>
    public static string NormalizeSku(string? sku) => ProductoValidator.NormalizeSku(sku);

    public static Result<Producto> Create(ProductoData data)
    {
        var producto = new Producto();
        var errors = producto.Update(data);
        return errors.Count == 0 ? Result<Producto>.Success(producto) : Result<Producto>.Failure(errors);
    }

    /// <summary>
    /// Valida y aplica los datos. Si hay errores, el producto conserva sus valores anteriores.
    /// </summary>
    public IReadOnlyList<ValidationError> Update(ProductoData data)
    {
        var normalized = ProductoValidator.Normalize(data);
        var errors = ProductoValidator.Validate(normalized);
        if (errors.Count > 0)
        {
            return errors;
        }

        Sku = normalized.Sku;
        ProductSatKey = normalized.ProductSatKey;
        UnitKey = normalized.UnitKey;
        Description = normalized.Description;
        Unit = normalized.Unit;
        return errors;
    }

    public void AddToBlacklist() => IsBlacklisted = true;

    public void RemoveFromBlacklist() => IsBlacklisted = false;
}
