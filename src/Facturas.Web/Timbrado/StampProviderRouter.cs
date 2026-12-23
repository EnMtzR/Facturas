using Facturas.Domain;
using Facturas.Domain.Timbrado;

namespace Facturas.Web.Timbrado;

/// <summary>
/// Enrutador de Proveedores de timbrado. Las operaciones nuevas van al proveedor elegido en la
/// máquina; las posteriores (descargas, correo, cancelación, estado y verificación) van al
/// proveedor guardado en cada documento o Intento de timbrado.
/// </summary>
public sealed class StampProviderRouter : IStampProvider
{
    private readonly Dictionary<string, IStampProvider> _providers;
    private readonly string _currentName;

    public StampProviderRouter(
        string? currentName,
        params (string Name, IStampProvider Provider)[] providers)
    {
        _providers = new Dictionary<string, IStampProvider>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, provider) in providers)
        {
            var canonical = Facturas.Domain.Timbrado.StampProviderNames.Normalize(name);
            if (canonical is not null)
            {
                _providers[canonical] = provider;
            }
        }

        _currentName = Facturas.Domain.Timbrado.StampProviderNames.Normalize(currentName)
            ?? Facturas.Domain.Timbrado.StampProviderNames.Default;
        if (!_providers.ContainsKey(_currentName) &&
            _providers.TryGetValue(Facturas.Domain.Timbrado.StampProviderNames.Default, out _))
        {
            _currentName = Facturas.Domain.Timbrado.StampProviderNames.Default;
        }
    }

    public string CurrentProviderName => _currentName;

    public IStampProvider Current => _providers[_currentName];

    public StampProviderCapabilities Capabilities => Current.Capabilities;

    public StampProviderCapabilities CapabilitiesFor(string? providerName) =>
        TryResolve(providerName, out var provider)
            ? provider.Capabilities
            : StampProviderCapabilities.None;

    public Task<StampResult> StampAsync(
        StampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default) =>
        Current.StampAsync(request, idempotencyKey, cancellationToken);

    public Task<StampResult> StampAsync(
        StampRequest request,
        Guid idempotencyKey,
        string? providerName,
        CancellationToken cancellationToken = default) =>
        TryResolve(providerName, out var provider)
            ? provider.StampAsync(request, idempotencyKey, providerName, cancellationToken)
            : Task.FromResult(StampResult.Rejected(UnknownProviderMessage(providerName)));

    public Task<Result<StampResult?>> FindStampedAsync(
        StampLookupCriteria criteria,
        CancellationToken cancellationToken = default) =>
        TryResolve(criteria.ProviderName, out var provider)
            ? provider.FindStampedAsync(criteria, cancellationToken)
            : Task.FromResult(Result<StampResult?>.Failure(
                [new("Timbrado", UnknownProviderMessage(criteria.ProviderName))]));

    public Task<StampResult> StampPaymentAsync(
        PaymentStampRequest request,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default) =>
        Current.StampPaymentAsync(request, idempotencyKey, cancellationToken);

    public Task<StampResult> StampPaymentAsync(
        PaymentStampRequest request,
        Guid idempotencyKey,
        string? providerName,
        CancellationToken cancellationToken = default) =>
        TryResolve(providerName, out var provider)
            ? provider.StampPaymentAsync(request, idempotencyKey, providerName, cancellationToken)
            : Task.FromResult(StampResult.Rejected(UnknownProviderMessage(providerName)));

    public Task<Result<StampResult?>> FindStampedPaymentAsync(
        PaymentLookupCriteria criteria,
        CancellationToken cancellationToken = default) =>
        TryResolve(criteria.ProviderName, out var provider)
            ? provider.FindStampedPaymentAsync(criteria, cancellationToken)
            : Task.FromResult(Result<StampResult?>.Failure(
                [new("Timbrado", UnknownProviderMessage(criteria.ProviderName))]));

    public Task<Result<StampFile>> DownloadXmlAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        Current.DownloadXmlAsync(providerInvoiceId, cancellationToken);

    public Task<Result<StampFile>> DownloadXmlAsync(
        StampDocumentReference reference,
        CancellationToken cancellationToken = default) =>
        TryResolve(reference.ProviderName, out var provider)
            ? provider.DownloadXmlAsync(reference, cancellationToken)
            : Task.FromResult(Failure<StampFile>(UnknownProviderMessage(reference.ProviderName)));

    public Task<Result<StampFile>> DownloadPdfAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        Current.DownloadPdfAsync(providerInvoiceId, cancellationToken);

    public Task<Result<StampFile>> DownloadPdfAsync(
        StampDocumentReference reference,
        CancellationToken cancellationToken = default) =>
        TryResolve(reference.ProviderName, out var provider)
            ? provider.DownloadPdfAsync(reference, cancellationToken)
            : Task.FromResult(Failure<StampFile>(UnknownProviderMessage(reference.ProviderName)));

    public Task<Result> SendEmailAsync(
        string providerInvoiceId,
        string email,
        CancellationToken cancellationToken = default) =>
        Current.SendEmailAsync(providerInvoiceId, email, cancellationToken);

    public Task<Result> SendEmailAsync(
        StampDocumentReference reference,
        string email,
        CancellationToken cancellationToken = default) =>
        TryResolve(reference.ProviderName, out var provider)
            ? provider.SendEmailAsync(reference, email, cancellationToken)
            : Task.FromResult(Result.Failure(
                [new("Correo", UnknownProviderMessage(reference.ProviderName))]));

    public Task<CancellationProviderResult> CancelAsync(
        string providerInvoiceId,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default) =>
        Current.CancelAsync(providerInvoiceId, reasonCode, replacementUuid, cancellationToken);

    public Task<CancellationProviderResult> CancelAsync(
        StampDocumentReference reference,
        string reasonCode,
        string? replacementUuid,
        CancellationToken cancellationToken = default) =>
        TryResolve(reference.ProviderName, out var provider)
            ? provider.CancelAsync(reference, reasonCode, replacementUuid, cancellationToken)
            : Task.FromResult(CancellationProviderResult.Failed(
                UnknownProviderMessage(reference.ProviderName)));

    public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        string providerInvoiceId,
        CancellationToken cancellationToken = default) =>
        Current.GetStatusAsync(providerInvoiceId, cancellationToken);

    public Task<Result<InvoiceStatusSnapshot>> GetStatusAsync(
        StampDocumentReference reference,
        CancellationToken cancellationToken = default) =>
        TryResolve(reference.ProviderName, out var provider)
            ? provider.GetStatusAsync(reference, cancellationToken)
            : Task.FromResult(Failure<InvoiceStatusSnapshot>(
                UnknownProviderMessage(reference.ProviderName)));

    private bool TryResolve(string? providerName, out IStampProvider provider)
    {
        var canonical = string.IsNullOrWhiteSpace(providerName)
            ? Facturas.Domain.Timbrado.StampProviderNames.Default
            : Facturas.Domain.Timbrado.StampProviderNames.Normalize(providerName);

        if (canonical is not null && _providers.TryGetValue(canonical, out var found))
        {
            provider = found;
            return true;
        }

        provider = null!;
        return false;
    }

    private static string UnknownProviderMessage(string? providerName) =>
        $"El Proveedor de timbrado \"{providerName}\" no está registrado en esta máquina.";

    private static Result<T> Failure<T>(string message) =>
        Result<T>.Failure([new("Timbrado", message)]);
}
