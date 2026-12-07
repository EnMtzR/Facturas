namespace Facturas.Domain.Configuracion;

/// <summary>
/// Valor global del Factor que se aplica al valor unitario de los Conceptos de un
/// Borrador de factura de origen XML. Se configura una sola vez y se reutiliza.
/// </summary>
public sealed class Factor
{
    /// <summary>
    /// Valor inicial mientras la persona configura el Factor en la aplicación.
    /// </summary>
    public const decimal DefaultValue = 1.35m;

    public int Id { get; private set; }

    public decimal Value { get; private set; }

    private Factor()
    {
    }

    public static Result<Factor> Create(decimal value)
    {
        var factor = new Factor();
        var errors = factor.Update(value);
        return errors.Count == 0 ? Result<Factor>.Success(factor) : Result<Factor>.Failure(errors);
    }

    /// <summary>
    /// Devuelve el valor vigente sin persistir, para mostrar el Factor antes de que
    /// exista una configuración guardada.
    /// </summary>
    public static Factor Default() => new() { Value = DefaultValue };

    /// <summary>
    /// Valida y aplica el nuevo valor. Si hay errores, conserva el anterior.
    /// </summary>
    public IReadOnlyList<ValidationError> Update(decimal value)
    {
        if (value <= 0m)
        {
            return [new(nameof(Value), "El Factor debe ser mayor que cero.")];
        }

        Value = value;
        return [];
    }
}
