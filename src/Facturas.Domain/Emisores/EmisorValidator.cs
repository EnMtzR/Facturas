using System.Text.RegularExpressions;

namespace Facturas.Domain.Emisores;

internal static class EmisorValidator
{
    private static readonly Regex RfcFormat = new(
        "^[A-ZÑ&]{3,4}\\d{6}[A-Z0-9]{3}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public const int MaxRazonSocialLength = 254;

    public const int MaxSerieLength = 25;

    public static EmisorData Normalize(EmisorData data) => new(
        (data.Rfc ?? string.Empty).Trim().ToUpperInvariant(),
        (data.RazonSocial ?? string.Empty).Trim(),
        (data.RegimenFiscal ?? string.Empty).Trim(),
        (data.CodigoPostalExpedicion ?? string.Empty).Trim(),
        (data.Serie ?? string.Empty).Trim());

    public static IReadOnlyList<ValidationError> Validate(EmisorData data)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrEmpty(data.Rfc))
        {
            errors.Add(new(nameof(Emisor.Rfc), "El RFC es obligatorio."));
        }
        else if (!RfcFormat.IsMatch(data.Rfc))
        {
            errors.Add(new(nameof(Emisor.Rfc), "El RFC no tiene un formato válido."));
        }

        if (string.IsNullOrEmpty(data.RazonSocial))
        {
            errors.Add(new(nameof(Emisor.RazonSocial), "La razón social es obligatoria."));
        }
        else if (data.RazonSocial.Length > MaxRazonSocialLength)
        {
            errors.Add(new(nameof(Emisor.RazonSocial), $"La razón social no debe exceder {MaxRazonSocialLength} caracteres."));
        }

        if (string.IsNullOrEmpty(data.RegimenFiscal))
        {
            errors.Add(new(nameof(Emisor.RegimenFiscal), "El régimen fiscal es obligatorio."));
        }
        else if (!RegimenFiscalCatalog.Codigos.Contains(data.RegimenFiscal))
        {
            errors.Add(new(nameof(Emisor.RegimenFiscal), "El régimen fiscal no es válido."));
        }

        if (string.IsNullOrEmpty(data.CodigoPostalExpedicion))
        {
            errors.Add(new(nameof(Emisor.CodigoPostalExpedicion), "El código postal de expedición es obligatorio."));
        }
        else if (data.CodigoPostalExpedicion.Length != 5 || !data.CodigoPostalExpedicion.All(char.IsAsciiDigit))
        {
            errors.Add(new(nameof(Emisor.CodigoPostalExpedicion), "El código postal de expedición debe tener 5 dígitos."));
        }

        if (string.IsNullOrEmpty(data.Serie))
        {
            errors.Add(new(nameof(Emisor.Serie), "La serie es obligatoria."));
        }
        else if (data.Serie.Length > MaxSerieLength)
        {
            errors.Add(new(nameof(Emisor.Serie), $"La serie no debe exceder {MaxSerieLength} caracteres."));
        }

        return errors;
    }
}
