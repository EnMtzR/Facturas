namespace Facturas.Domain.Emisores;

/// <summary>
/// Datos fiscales capturables del <see cref="Emisor"/>, tal como llegan del formulario.
/// </summary>
public sealed record EmisorData(
    string Rfc,
    string RazonSocial,
    string RegimenFiscal,
    string CodigoPostalExpedicion,
    string Serie);
