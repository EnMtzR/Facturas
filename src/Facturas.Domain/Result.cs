namespace Facturas.Domain;

/// <summary>
/// Resultado de una operación de dominio que no devuelve valor y puede fallar con errores de validación.
/// </summary>
public sealed class Result
{
    private Result(IReadOnlyList<ValidationError> errors)
    {
        Errors = errors;
    }

    public IReadOnlyList<ValidationError> Errors { get; }

    public bool IsSuccess => Errors.Count == 0;

    public static Result Success() => new([]);

    public static Result Failure(IReadOnlyList<ValidationError> errors) => new(errors);
}

/// <summary>
/// Resultado de una operación de dominio que puede fallar con errores de validación.
/// </summary>
public sealed class Result<T>
{
    private Result(T? value, IReadOnlyList<ValidationError> errors)
    {
        Value = value;
        Errors = errors;
    }

    public T? Value { get; }

    public IReadOnlyList<ValidationError> Errors { get; }

    public bool IsSuccess => Errors.Count == 0;

    public static Result<T> Success(T value) => new(value, []);

    public static Result<T> Failure(IReadOnlyList<ValidationError> errors) => new(default, errors);
}

/// <summary>
/// Error de validación asociado al campo que lo provocó. El mensaje se muestra al usuario en español.
/// </summary>
public sealed record ValidationError(string Field, string Message);
