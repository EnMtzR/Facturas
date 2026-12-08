using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Facturas.Domain.Productos;

namespace Facturas.Domain.Facturacion;

/// <summary>
/// Lee un CFDI 4.0 de ingreso y entrega su UUID de Timbre Fiscal Digital y sus Conceptos con
/// cantidad, datos fiscales, valor unitario y tasa de IVA. Confía en el contenido del archivo:
/// no valida su autenticidad ante el SAT.
/// </summary>
public static class CfdiParser
{
    private static readonly XNamespace Cfdi = "http://www.sat.gob.mx/cfd/4";

    private const NumberStyles DecimalStyles =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    public static Result<SourceCfdi> Parse(Stream stream)
    {
        XDocument document;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            };
            using var reader = XmlReader.Create(stream, settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return Failure("Archivo", "El archivo no es un XML válido.");
        }

        var root = document.Root;
        if (root is null || root.Name.LocalName != "Comprobante")
        {
            return Failure(
                "Comprobante",
                "El archivo no es un CFDI 4.0: no se encontró el nodo Comprobante del SAT.");
        }

        if (root.Name != Cfdi + "Comprobante")
        {
            return WrongVersion(root);
        }

        if (Attribute(root, "Version") != "4.0")
        {
            return WrongVersion(root);
        }

        var tipo = Attribute(root, "TipoDeComprobante");
        if (tipo != "I")
        {
            return tipo.Length == 0
                ? Failure("TipoDeComprobante", "El archivo no es un CFDI de ingreso: falta TipoDeComprobante.")
                : Failure("TipoDeComprobante", "El archivo no es un CFDI de ingreso (TipoDeComprobante I).");
        }

        var conceptNodes = root.Element(Cfdi + "Conceptos")?.Elements(Cfdi + "Concepto").ToList();
        if (conceptNodes is null || conceptNodes.Count == 0)
        {
            return Failure("Conceptos", "El CFDI no tiene Conceptos.");
        }

        var concepts = new List<SourceConcept>();
        var errors = new List<ValidationError>();
        for (var index = 0; index < conceptNodes.Count; index++)
        {
            var concept = ReadConcept(conceptNodes[index], $"Concepto {index + 1}", errors);
            if (concept is not null)
            {
                concepts.Add(concept);
            }
        }

        return errors.Count > 0
            ? Result<SourceCfdi>.Failure(errors)
            : Result<SourceCfdi>.Success(new SourceCfdi(ReadTimbreUuid(root), concepts));
    }

    /// <summary>
    /// Toma el UUID del Timbre Fiscal Digital del Complemento. Un CFDI sin timbre —por ejemplo,
    /// un borrador exportado— se acepta con UUID nulo.
    /// </summary>
    private static string? ReadTimbreUuid(XElement root)
    {
        var timbre = root
            .Element(Cfdi + "Complemento")?
            .Elements()
            .FirstOrDefault(element => element.Name.LocalName == "TimbreFiscalDigital");
        var uuid = timbre is null ? string.Empty : Attribute(timbre, "UUID");
        return uuid.Length > 0 ? uuid : null;
    }

    /// <summary>
    /// Lee y valida un Concepto. Devuelve null cuando acumuló errores en <paramref name="errors"/>.
    /// </summary>
    private static SourceConcept? ReadConcept(XElement node, string label, List<ValidationError> errors)
    {
        var valid = true;

        var productSatKey = Attribute(node, "ClaveProdServ");
        var unitKey = Attribute(node, "ClaveUnidad");
        var description = Attribute(node, "Descripcion");
        var unit = Attribute(node, "Unidad");
        var quantityText = Attribute(node, "Cantidad");
        var unitValueText = Attribute(node, "ValorUnitario");

        if (productSatKey.Length == 0)
        {
            errors.Add(new(label, $"{label}: falta la clave de producto SAT."));
            valid = false;
        }

        if (unitKey.Length == 0)
        {
            errors.Add(new(label, $"{label}: falta la clave de unidad."));
            valid = false;
        }

        if (description.Length == 0)
        {
            errors.Add(new(label, $"{label}: falta la descripción."));
            valid = false;
        }

        if (!TryParseDecimal(quantityText, out var quantity))
        {
            errors.Add(new(label, $"{label}: la cantidad no es un número válido."));
            valid = false;
        }

        if (!TryParseDecimal(unitValueText, out var unitValue))
        {
            errors.Add(new(label, $"{label}: el valor unitario no es un número válido."));
            valid = false;
        }

        if (!TryReadTaxRate(node, label, errors, out var taxRate))
        {
            valid = false;
        }

        return valid
            ? new SourceConcept(
                Producto.ResolveSku(
                    Attribute(node, "NoIdentificacion"),
                    productSatKey,
                    unitKey,
                    description),
                productSatKey,
                unitKey,
                description,
                unit,
                quantity,
                unitValue,
                taxRate)
            : null;
    }

    /// <summary>
    /// Toma la tasa de IVA (Impuesto 002) del Concepto. Sin traslado de IVA, la tasa es
    /// cero. El IVA exento se rechaza porque el modelo solo maneja tasas.
    /// </summary>
    private static bool TryReadTaxRate(
        XElement concept,
        string label,
        List<ValidationError> errors,
        out decimal rate)
    {
        rate = 0m;

        var traslado = IvaTraslado(concept);
        if (traslado is null)
        {
            return true;
        }

        var factor = Attribute(traslado, "TipoFactor");
        if (factor == "Exento")
        {
            errors.Add(new(label, $"{label}: el IVA exento no está soportado."));
            return false;
        }

        if (factor.Length > 0 && factor != "Tasa")
        {
            errors.Add(new(label, $"{label}: el tipo de factor de IVA {factor} no está soportado."));
            return false;
        }

        var rateText = Attribute(traslado, "TasaOCuota");
        if (rateText.Length == 0)
        {
            errors.Add(new(label, $"{label}: falta la tasa de IVA."));
            return false;
        }

        if (!TryParseDecimal(rateText, out rate))
        {
            errors.Add(new(label, $"{label}: la tasa de IVA no es un número válido."));
            return false;
        }

        return true;
    }

    private static XElement? IvaTraslado(XElement concept) =>
        concept.Element(Cfdi + "Impuestos")?
            .Element(Cfdi + "Traslados")?
            .Elements(Cfdi + "Traslado")
            .FirstOrDefault(candidate => Attribute(candidate, "Impuesto") == "002");

    private static Result<SourceCfdi> WrongVersion(XElement root) =>
        Failure(
            "Version",
            $"El archivo no es un CFDI 4.0: la versión es {OrUnknown(Attribute(root, "Version"))}.");

    private static string Attribute(XElement element, string name) =>
        ((string?)element.Attribute(name))?.Trim() ?? string.Empty;

    private static bool TryParseDecimal(string value, out decimal result) =>
        decimal.TryParse(value, DecimalStyles, CultureInfo.InvariantCulture, out result);

    private static string OrUnknown(string value) => value.Length > 0 ? value : "desconocida";

    private static Result<SourceCfdi> Failure(string field, string message) =>
        Result<SourceCfdi>.Failure([new ValidationError(field, message)]);
}
