namespace Facturas.Domain.Common;

/// <summary>
/// Redondeo monetario del sistema: dos decimales, alejándose de cero en el punto medio.
/// </summary>
public static class Money
{
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
