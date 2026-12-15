using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

public static class RequestValidator
{
    /// <summary>InvalidPeriod (StartDate &gt; EndDate), MissingField (empty EventId), MissingDataKey.</summary>
    public static IReadOnlyList<CalculationError> Validate(
        CalculationRequest request, IReadOnlyCollection<string> requiredDataKeys)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(requiredDataKeys);

        var errors = new List<CalculationError>();

        if (string.IsNullOrWhiteSpace(request.EventId))
        {
            errors.Add(CalculationError.Validation(ErrorCode.MissingField, "'EventId' must not be empty."));
        }

        if (request.StartDate > request.EndDate)
        {
            errors.Add(CalculationError.Validation(
                ErrorCode.InvalidPeriod,
                $"StartDate {request.StartDate:yyyy-MM-dd} is after EndDate {request.EndDate:yyyy-MM-dd}."));
        }

        foreach (var key in requiredDataKeys.Distinct(StringComparer.Ordinal))
        {
            if (!request.Data.TryGet(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                errors.Add(CalculationError.Validation(ErrorCode.MissingDataKey, $"Required Data key '{key}' is missing or empty."));
            }
        }

        return errors;
    }
}
