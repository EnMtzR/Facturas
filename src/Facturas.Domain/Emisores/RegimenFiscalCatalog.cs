namespace Facturas.Domain.Emisores;

/// <summary>
/// Catálogo c_RegimenFiscal del SAT: los regímenes con los que se puede emitir una factura.
/// </summary>
public sealed record RegimenFiscalSat(string Code, string Description);

public static class RegimenFiscalCatalog
{
    public static IReadOnlyList<RegimenFiscalSat> All { get; } =
    [
        new("601", "General de Ley Personas Morales"),
        new("603", "Personas Morales con Fines no Lucrativos"),
        new("605", "Sueldos y Salarios e Ingresos Asimilados a Salarios"),
        new("606", "Arrendamiento"),
        new("607", "Régimen de Enajenación o Adquisición de Bienes"),
        new("608", "Demás ingresos"),
        new("609", "Consolidación"),
        new("610", "Residentes en el Extranjero sin Establecimiento Permanente en México"),
        new("611", "Ingresos por Dividendos (socios y accionistas)"),
        new("612", "Personas Físicas con Actividades Empresariales y Profesionales"),
        new("614", "Ingresos por intereses"),
        new("615", "Régimen de los ingresos por obtención de premios"),
        new("616", "Sin obligaciones fiscales"),
        new("620", "Sociedades Cooperativas de Producción que optan por diferir sus ingresos"),
        new("621", "Incorporación Fiscal"),
        new("622", "Actividades Agrícolas, Ganaderas, Silvícolas y Pesqueras"),
        new("623", "Opcional para Grupos de Sociedades"),
        new("624", "Coordinados"),
        new("625", "Régimen de las Actividades Empresariales con ingresos a través de Plataformas Tecnológicas"),
        new("626", "Régimen Simplificado de Confianza"),
        new("628", "Hidrocarburos"),
        new("629", "De los Regímenes Fiscales Preferentes y de las Empresas Multinacionales"),
        new("630", "Enajenación de acciones en bolsa de valores"),
    ];

    public static IReadOnlySet<string> Codes { get; } = All.Select(r => r.Code).ToHashSet(StringComparer.Ordinal);
}
