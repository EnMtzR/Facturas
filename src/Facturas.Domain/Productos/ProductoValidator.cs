namespace Facturas.Domain.Productos;

internal static class ProductoValidator
{
    public static ProductoData Normalize(ProductoData data) => new(
        NormalizeSku(data.Sku),
        (data.ProductSatKey ?? string.Empty).Trim(),
        (data.UnitKey ?? string.Empty).Trim().ToUpperInvariant(),
        (data.Description ?? string.Empty).Trim(),
        (data.Unit ?? string.Empty).Trim());

    /// <summary>
    /// El SKU se identifica sin espacios en los extremos, en mayúsculas y sin espacios dobles.
    /// </summary>
    public static string NormalizeSku(string? sku)
    {
        var trimmed = (sku ?? string.Empty).Trim();
        return string.Join(' ', trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToUpperInvariant();
    }

    public static IReadOnlyList<ValidationError> Validate(ProductoData data)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrEmpty(data.Sku))
        {
            errors.Add(new(nameof(Producto.Sku), "El SKU es obligatorio."));
        }
        else if (data.Sku.Length > Producto.MaxSkuLength)
        {
            errors.Add(new(nameof(Producto.Sku), $"El SKU no debe exceder {Producto.MaxSkuLength} caracteres."));
        }

        if (string.IsNullOrEmpty(data.ProductSatKey))
        {
            errors.Add(new(nameof(Producto.ProductSatKey), "La clave de producto SAT es obligatoria."));
        }
        else if (data.ProductSatKey.Length != Producto.ProductSatKeyLength || !data.ProductSatKey.All(char.IsAsciiDigit))
        {
            errors.Add(new(nameof(Producto.ProductSatKey), "La clave de producto SAT debe tener 8 dígitos."));
        }

        if (string.IsNullOrEmpty(data.UnitKey))
        {
            errors.Add(new(nameof(Producto.UnitKey), "La clave de unidad es obligatoria."));
        }
        else if (data.UnitKey.Length > Producto.MaxUnitKeyLength)
        {
            errors.Add(new(nameof(Producto.UnitKey), $"La clave de unidad no debe exceder {Producto.MaxUnitKeyLength} caracteres."));
        }

        if (string.IsNullOrEmpty(data.Description))
        {
            errors.Add(new(nameof(Producto.Description), "La descripción es obligatoria."));
        }
        else if (data.Description.Length > Producto.MaxDescriptionLength)
        {
            errors.Add(new(nameof(Producto.Description), $"La descripción no debe exceder {Producto.MaxDescriptionLength} caracteres."));
        }

        if (data.Unit.Length > Producto.MaxUnitLength)
        {
            errors.Add(new(nameof(Producto.Unit), $"La unidad no debe exceder {Producto.MaxUnitLength} caracteres."));
        }

        return errors;
    }
}
