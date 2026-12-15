using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

public sealed record RuleValue(
    string RuleCode,
    string Key,
    decimal Value,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    string SourceId,
    string Version)
{
    public bool Covers(DateOnly date) => date >= ValidFrom && (ValidTo is null || date <= ValidTo);

    public SourceReference ToSource() => new("Rule", SourceId, Key, Version, ValidFrom, ValidTo);
}
