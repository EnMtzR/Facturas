using System.Net.Http.Headers;
using Fiscalapi.Abstractions;
using Fiscalapi.Common;
using Fiscalapi.Http;
using Fiscalapi.Models;
using Fiscalapi.Services;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Construye el cliente del SDK oficial con un <see cref="HttpClient"/> propio, para ampliar
/// el timeout fijo de 30 segundos que usa la fábrica del SDK.
/// </summary>
public sealed class SdkFiscalapiInvoiceClient(IInvoiceService invoices) : IFiscalapiInvoiceClient
{
    public Task<ApiResponse<Invoice>> CreateAsync(Invoice invoice, string idempotencyKey) =>
        invoices.CreateAsync(invoice, idempotencyKey);

    public Task<ApiResponse<PagedList<Invoice>>> GetListAsync(InvoiceListFilters filters) =>
        invoices.GetListAsync(filters);

    public Task<ApiResponse<FileResponse>> GetXmlAsync(string invoiceId) => invoices.GetXmlAsync(invoiceId);

    public Task<ApiResponse<FileResponse>> GetPdfAsync(CreatePdfRequest request) => invoices.GetPdfAsync(request);

    public Task<ApiResponse<bool>> SendAsync(SendInvoiceRequest request) => invoices.SendAsync(request);

    public Task<ApiResponse<CancelInvoiceResponse>> CancelAsync(CancelInvoiceRequest request) =>
        invoices.CancelAsync(request);

    public Task<ApiResponse<InvoiceStatusResponse>> GetStatusAsync(InvoiceStatusRequest request) =>
        invoices.GetStatusAsync(request);

    public static SdkFiscalapiInvoiceClient Create(FiscalapiOptions options)
    {
        if (options.ConfigurationError is string error)
        {
            throw new InvalidOperationException(error);
        }

        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(options.ApiUrl!),
            Timeout = options.Timeout,
        };
        httpClient.DefaultRequestHeaders.Add("X-API-KEY", options.ApiKey);
        httpClient.DefaultRequestHeaders.Add("X-TENANT-KEY", options.Tenant);
        httpClient.DefaultRequestHeaders.Add("X-API-VERSION", "v4");
        httpClient.DefaultRequestHeaders.Add("X-TIME-ZONE", "America/Mexico_City");
        httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var service = new InvoiceService(new FiscalApiHttpClient(httpClient), "v4");
        return new SdkFiscalapiInvoiceClient(service);
    }
}
