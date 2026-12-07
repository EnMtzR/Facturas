using Facturas.Domain.Configuracion;

namespace Facturas.Domain.Tests.Configuracion;

public class FactorTests
{
    [Fact]
    public void Create_rejects_zero_and_negative_values_with_a_spanish_message()
    {
        var zero = Factor.Create(0m);
        var negative = Factor.Create(-1m);

        Assert.False(zero.IsSuccess);
        Assert.False(negative.IsSuccess);
        Assert.Equal("El Factor debe ser mayor que cero.", Assert.Single(zero.Errors).Message);
        Assert.Equal("El Factor debe ser mayor que cero.", Assert.Single(negative.Errors).Message);
    }

    [Fact]
    public void Create_accepts_a_positive_value()
    {
        var result = Factor.Create(1.35m);

        Assert.True(result.IsSuccess);
        Assert.Equal(1.35m, result.Value!.Value);
    }

    [Fact]
    public void Update_rejects_an_invalid_value_and_keeps_the_previous_one()
    {
        var factor = Factor.Create(1.35m).Value!;

        var errors = factor.Update(0m);

        Assert.Equal("El Factor debe ser mayor que cero.", Assert.Single(errors).Message);
        Assert.Equal(1.35m, factor.Value);
    }

    [Fact]
    public void Default_is_the_value_shown_before_the_factor_is_configured()
    {
        Assert.Equal(1.35m, Factor.Default().Value);
    }
}
