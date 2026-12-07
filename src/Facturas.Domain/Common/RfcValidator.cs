using System.Text.RegularExpressions;

namespace Facturas.Domain.Common;

/// <summary>
/// Reglas compartidas del RFC mexicano: formato y fecha de nacimiento o constitución.
/// </summary>
public static class RfcValidator
{
    private static readonly Regex Format = new(
        "^[A-ZÑ&]{3,4}\\d{6}[A-Z0-9]{3}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValid(string rfc) => Format.IsMatch(rfc) && HasValidDatePart(rfc);

    /// <summary>
    /// El RFC lleva YYMMDD en las posiciones 4-9 (persona moral) o 5-10 (persona física).
    /// </summary>
    private static bool HasValidDatePart(string rfc)
    {
        var dateStart = rfc.Length == 12 ? 3 : 4;
        var month = int.Parse(rfc.AsSpan(dateStart + 2, 2));
        var day = int.Parse(rfc.AsSpan(dateStart + 4, 2));

        if (month is < 1 or > 12)
        {
            return false;
        }

        // El año de dos dígitos no define el siglo; se usa un año bisiesto para admitir el 29 de febrero.
        return day >= 1 && day <= DateTime.DaysInMonth(2000, month);
    }
}
