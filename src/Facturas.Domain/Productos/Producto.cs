using System.Security.Cryptography;
using System.Text;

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
    /// Un Producto en lista negra no se factura y no debe aparecer en los selectores de facturación.
    /// </summary>
    public bool IsBlacklisted { get; private set; }

    private Producto()
    {
    }

    /// <summary>
    /// Normaliza el SKU: sin espacios en los extremos, en mayúsculas y sin espacios dobles.
    /// </summary>
    public static string NormalizeSku(string? sku) => ProductoValidator.NormalizeSku(sku);

    /// <summary>
    /// Resuelve la identidad del Producto a partir de un Concepto del CFDI de origen. Usa el
    /// NoIdentificacion normalizado; si viene vacío, cae a clave de producto SAT + clave de
    /// unidad + descripción normalizada (ver ADR-0001). Si esa llave no cabe en el límite del
    /// SKU, se acorta con un hash estable de la llave completa.
    /// </summary>
    public static string ResolveSku(
        string? noIdentificacion,
        string productSatKey,
        string unitKey,
        string description)
    {
        var sku = NormalizeSku(noIdentificacion);
        if (sku.Length > 0)
        {
            return sku;
        }

        var productKey = NormalizeSku(productSatKey);
        var unit = NormalizeSku(unitKey);
        var fullKey = $"{productKey} {unit} {NormalizeSku(description)}";
        if (fullKey.Length <= MaxSkuLength)
        {
            return fullKey;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullKey)))[..32];
        return $"{productKey} {unit} {hash}";
    }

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
