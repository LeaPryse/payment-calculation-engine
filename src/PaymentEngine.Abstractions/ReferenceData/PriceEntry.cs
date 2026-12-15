using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

public sealed record PriceEntry(
    string PriceListCode,
    string Key,
    decimal Amount,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    string SourceId,
    string Version)
{
    public bool Covers(DateOnly date) => date >= ValidFrom && (ValidTo is null || date <= ValidTo);

    public SourceReference ToSource() => new("PriceList", SourceId, Key, Version, ValidFrom, ValidTo);
}
