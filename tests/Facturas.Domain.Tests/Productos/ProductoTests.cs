using Facturas.Domain.Productos;

namespace Facturas.Domain.Tests.Productos;

public class ProductoTests
{
    private static ProductoData ValidData() => new(
        Sku: "ANT2",
        ProductSatKey: "43221703",
        UnitKey: "H87",
        Description: "Antena para TV de PVC modelo T 3 mts",
        Unit: "Pieza");

    [Fact]
    public void Create_with_valid_data_keeps_every_field()
    {
        var result = Producto.Create(ValidData());

        Assert.True(result.IsSuccess);
        var producto = result.Value!;
        Assert.Equal("ANT2", producto.Sku);
        Assert.Equal("43221703", producto.ProductSatKey);
        Assert.Equal("H87", producto.UnitKey);
        Assert.Equal("Antena para TV de PVC modelo T 3 mts", producto.Description);
        Assert.Equal("Pieza", producto.Unit);
    }

    [Fact]
    public void Create_normalizes_sku_and_trims_fields()
    {
        var result = Producto.Create(ValidData() with
        {
            Sku = "  ant   2  ",
            ProductSatKey = " 43221703 ",
            UnitKey = " h87 ",
            Description = "  Antena para TV  ",
            Unit = " Pieza ",
        });

        Assert.True(result.IsSuccess);
        var producto = result.Value!;
        Assert.Equal("ANT 2", producto.Sku);
        Assert.Equal("43221703", producto.ProductSatKey);
        Assert.Equal("H87", producto.UnitKey);
        Assert.Equal("Antena para TV", producto.Description);
        Assert.Equal("Pieza", producto.Unit);
    }

    [Fact]
    public void Create_reports_every_empty_required_field_by_name()
    {
        var result = Producto.Create(new ProductoData("", " ", "", " ", ""));

        Assert.False(result.IsSuccess);
        Assert.Collection(
            result.Errors,
            e => Assert.Equal((nameof(Producto.Sku), "El SKU es obligatorio."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Producto.ProductSatKey), "La clave de producto SAT es obligatoria."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Producto.UnitKey), "La clave de unidad es obligatoria."), (e.Field, e.Message)),
            e => Assert.Equal((nameof(Producto.Description), "La descripción es obligatoria."), (e.Field, e.Message)));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("123456789")]
    [InlineData("1234567A")]
    public void Create_rejects_a_product_sat_key_that_is_not_eight_digits(string productSatKey)
    {
        var result = Producto.Create(ValidData() with { ProductSatKey = productSatKey });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(Producto.ProductSatKey), error.Field);
        Assert.Equal("La clave de producto SAT debe tener 8 dígitos.", error.Message);
    }

    [Fact]
    public void Update_with_invalid_data_keeps_the_previous_values()
    {
        var producto = Producto.Create(ValidData()).Value!;

        var errors = producto.Update(ValidData() with { ProductSatKey = "INVALIDO", Description = "Otra descripción" });

        Assert.NotEmpty(errors);
        Assert.Equal("43221703", producto.ProductSatKey);
        Assert.Equal("Antena para TV de PVC modelo T 3 mts", producto.Description);
    }

    [Fact]
    public void A_new_producto_is_not_in_the_blacklist()
    {
        var producto = Producto.Create(ValidData()).Value!;

        Assert.False(producto.IsBlacklisted);
    }

    [Fact]
    public void AddToBlacklist_marks_the_producto()
    {
        var producto = Producto.Create(ValidData()).Value!;

        producto.AddToBlacklist();

        Assert.True(producto.IsBlacklisted);
    }

    [Fact]
    public void RemoveFromBlacklist_unmarks_the_producto()
    {
        var producto = Producto.Create(ValidData()).Value!;
        producto.AddToBlacklist();

        producto.RemoveFromBlacklist();

        Assert.False(producto.IsBlacklisted);
    }

    [Fact]
    public void Updating_fiscal_data_keeps_the_blacklist_state()
    {
        var producto = Producto.Create(ValidData()).Value!;
        producto.AddToBlacklist();

        producto.Update(ValidData() with { Description = "Otra descripción" });

        Assert.True(producto.IsBlacklisted);
    }

    [Fact]
    public void ResolveSku_normalizes_no_identificacion_when_present()
    {
        Assert.Equal(
            "ANT 2",
            Producto.ResolveSku("  ant   2 ", "43221703", "H87", "Antena"));
    }

    [Fact]
    public void ResolveSku_falls_back_to_product_key_unit_and_description()
    {
        Assert.Equal(
            "43221703 H87 ANTENA PARA TV",
            Producto.ResolveSku(null, "43221703", "h87", "  Antena   para TV "));
    }

    [Fact]
    public void ResolveSku_is_stable_and_bounded_for_long_descriptions()
    {
        var description = new string('A', 500);

        var first = Producto.ResolveSku("", "43221703", "H87", description);
        var second = Producto.ResolveSku("", "43221703", "H87", description);
        var other = Producto.ResolveSku("", "43221703", "H87", description + "B");

        Assert.Equal(first, second);
        Assert.True(first.Length <= Producto.MaxSkuLength);
        Assert.NotEqual(first, other);
    }
}
