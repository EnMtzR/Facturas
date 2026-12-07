namespace Facturas.Domain.Facturacion;

/// <summary>
/// Cálculo del Factor: multiplica el valor unitario y redondea hacia arriba a una décima
/// de peso. El Factor se aplica al valor unitario, nunca al importe de la línea.
/// </summary>
public static class FactorCalculator
{
    public static decimal Apply(decimal unitValue, decimal factor) =>
        decimal.Ceiling(unitValue * factor * 10m) / 10m;
}
