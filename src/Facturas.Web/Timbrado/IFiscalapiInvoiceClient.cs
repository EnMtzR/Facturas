using Fiscalapi.Common;
using Fiscalapi.Models;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Las tres operaciones del SDK oficial que el adaptador necesita. Aislarlas permite probar
/// el adaptador sin red y sin depender de la superficie completa del SDK.
/// </summary>
public interface IFiscalapiInvoiceClient
{
    Task<ApiResponse<Invoice>> CreateAsync(Invoice invoice);

    Task<ApiResponse<FileResponse>> GetXmlAsync(string invoiceId);

    Task<ApiResponse<FileResponse>> GetPdfAsync(CreatePdfRequest request);
}
