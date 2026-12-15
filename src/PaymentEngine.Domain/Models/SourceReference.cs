namespace PaymentEngine.Domain;

public sealed record SourceReference(
    string SourceType,
    string SourceId,
    string Key,
    string Version,
    DateOnly ValidFrom,
    DateOnly? ValidTo);
