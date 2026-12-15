namespace PaymentEngine.Domain;

public sealed record CalculationResult(
    string? EventId,
    CalculationStatus Status,
    string? SnapshotId,
    string? SnapshotVersion,
    string Currency,
    IReadOnlyList<MonthResult> Months,
    decimal Total,
    bool IsComplete,
    IReadOnlyList<CalculationError> Errors);
