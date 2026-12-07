namespace Facturas.Domain.Emisores;

/// <summary>
/// Datos fiscales capturables del <see cref="Emisor"/>, tal como llegan del formulario.
/// </summary>
public sealed record EmisorData(
    string Rfc,
    string LegalName,
    string RegimenFiscal,
    string ExpeditionPostalCode,
    string Serie);
