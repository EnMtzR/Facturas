using System.Globalization;
using Facturas.Domain.Clientes;
using Facturas.Domain.Cobranza;

namespace Facturas.Web.Models;

/// <summary>Lista de Pagos con sus filtros de Cliente y rango de fechas.</summary>
public sealed class PaymentIndexViewModel
{
    public required IReadOnlyList<Payment> Payments { get; init; }

    public required IReadOnlyList<Cliente> Clientes { get; init; }

    public DateTime? From { get; init; }

    public DateTime? To { get; init; }

    public int? ClienteId { get; init; }

    public bool HasFilters => From is not null || To is not null || ClienteId is not null;

    public string FromText => From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    public string ToText => To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    public static IReadOnlyList<Payment> Apply(
        IEnumerable<Payment> payments,
        DateTime? from,
        DateTime? to,
        int? clienteId) =>
        payments
            .Where(payment =>
                (from is null || payment.PaymentDate.Date >= from.Value.Date) &&
                (to is null || payment.PaymentDate.Date <= to.Value.Date) &&
                (clienteId is null || payment.ClienteId == clienteId))
            .OrderByDescending(payment => payment.PaymentDate)
            .ThenByDescending(payment => payment.Id)
            .ToList();
}
