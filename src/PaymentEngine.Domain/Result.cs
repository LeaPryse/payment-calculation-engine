namespace PaymentEngine.Domain;

public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, IReadOnlyList<CalculationError> errors, bool isSuccess)
    {
        _value = value;
        Errors = errors;
        IsSuccess = isSuccess;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot read Value of a failed result.");

    public IReadOnlyList<CalculationError> Errors { get; }

    public static Result<T> Success(T value) => new(value, Array.Empty<CalculationError>(), true);

    public static Result<T> Failure(params CalculationError[] errors) =>
        Failure((IEnumerable<CalculationError>)errors);

    public static Result<T> Failure(IEnumerable<CalculationError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        var list = errors.ToArray();
        if (list.Length == 0)
        {
            throw new ArgumentException("A failure requires at least one error.", nameof(errors));
        }

        return new Result<T>(default, list, false);
    }
}
