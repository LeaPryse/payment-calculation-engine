namespace PaymentEngine.Domain;

public sealed record CalculationRequest(
    string EventId,
    DateOnly StartDate,
    DateOnly EndDate,
    EventData Data);
