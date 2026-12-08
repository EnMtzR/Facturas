namespace Facturas.Domain.Timbrado;

/// <summary>
/// Archivo descargado del Proveedor de timbrado: XML timbrado o representación PDF de una Factura.
/// </summary>
public sealed record StampFile(byte[] Content, string FileName, string ContentType);
