namespace PaymentEngine.Domain;

public sealed record ComponentResult(
    string ComponentCode,
    int Layer,
    string Month,
    ComponentStatus Status,
    bool IsVatable,
    decimal? Amount,
    CalculationStep? Step);
