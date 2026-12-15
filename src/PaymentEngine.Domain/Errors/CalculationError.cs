namespace PaymentEngine.Domain;

public sealed record CalculationError(
    ErrorCode Code,
    ErrorCategory Category,
    string Message,
    string? ComponentCode = null,
    string? Month = null)
{
    public static CalculationError Validation(ErrorCode code, string message) =>
        new(code, ErrorCategory.Validation, message);

    public static CalculationError Configuration(ErrorCode code, string message, string? componentCode = null) =>
        new(code, ErrorCategory.Configuration, message, componentCode);

    public static CalculationError Calculation(
        ErrorCode code, string message, string? componentCode = null, string? month = null) =>
        new(code, ErrorCategory.Calculation, message, componentCode, month);
}
