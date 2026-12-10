namespace Facturas.Domain.Clientes;

/// <summary>
/// Catálogo c_UsoCFDI del SAT: la razón por la que el Cliente recibe la factura.
/// </summary>
public sealed record UsoCfdiSat(string Code, string Description);

public static class UsoCfdiCatalog
{
    public static IReadOnlyList<UsoCfdiSat> All { get; } =
    [
        new("G01", "Adquisición de mercancías"),
        new("G02", "Devoluciones, descuentos o bonificaciones"),
        new("G03", "Gastos en general"),
        new("I01", "Construcciones"),
        new("I02", "Mobiliario y equipo de oficina por inversiones"),
        new("I03", "Equipo de transporte"),
        new("I04", "Equipo de cómputo y accesorios"),
        new("I05", "Dados, troqueles, moldes, matrices y herramental"),
        new("I06", "Comunicaciones telefónicas"),
        new("I07", "Comunicaciones satelitales"),
        new("I08", "Otra maquinaria y equipo"),
        new("D01", "Honorarios médicos, dentales y gastos hospitalarios"),
        new("D02", "Gastos médicos por incapacidad o discapacidad"),
        new("D03", "Gastos funerales"),
        new("D04", "Donativos"),
        new("D05", "Intereses reales efectivamente pagados por créditos hipotecarios (casa habitación)"),
        new("D06", "Aportaciones voluntarias al SAR"),
        new("D07", "Primas por seguros de gastos médicos"),
        new("D08", "Gastos de transportación escolar obligatoria"),
        new("D09", "Depósitos en cuentas para el ahorro, primas que tengan como base planes de pensiones"),
        new("D10", "Pagos por servicios educativos (colegiaturas)"),
        new("S01", "Sin efectos fiscales"),
        new("CP01", "Pagos"),
        new("CN01", "Nómina"),
    ];

    public static IReadOnlySet<string> Codes { get; } = All.Select(u => u.Code).ToHashSet(StringComparer.Ordinal);

    public static UsoCfdiSat? Find(string? code) =>
        All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    public static string Describe(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return "—";
        }

        var item = Find(code);
        return item is null ? code : $"{item.Code} — {item.Description}";
    }
}
