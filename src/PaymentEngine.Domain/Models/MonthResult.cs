namespace PaymentEngine.Domain;

public sealed record MonthResult(
    MonthSlice Month,
    IReadOnlyList<ComponentResult> Lines,
    decimal Total,
    bool IsComplete);
