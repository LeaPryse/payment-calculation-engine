using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

public sealed class InMemoryReferenceDataSnapshot : IReferenceDataSnapshot
{
    private InMemoryReferenceDataSnapshot(
        string snapshotId, string version, string currency, IPriceListProvider priceLists, IRuleProvider rules)
    {
        SnapshotId = snapshotId;
        Version = version;
        Currency = currency;
        PriceLists = priceLists;
        Rules = rules;
    }

    public string SnapshotId { get; }

    public string Version { get; }

    public string Currency { get; }

    public IPriceListProvider PriceLists { get; }

    public IRuleProvider Rules { get; }

    /// <summary>Validates the data: OverlappingValidity, InvalidReferenceData. Copies the input into immutable collections.</summary>
    public static Result<InMemoryReferenceDataSnapshot> Create(
        string snapshotId,
        string version,
        string currency,
        IEnumerable<PriceEntry> prices,
        IEnumerable<RuleValue> rules)
    {
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(rules);

        var errors = ValidateHeader(snapshotId, version, currency);

        var priceIndex = EffectiveDatedIndex<PriceEntry>.Build(
            "Price", prices.ToArray(), p => p.PriceListCode, p => p.Key, p => p.ValidFrom, p => p.ValidTo);
        var ruleIndex = EffectiveDatedIndex<RuleValue>.Build(
            "Rule", rules.ToArray(), r => r.RuleCode, r => r.Key, r => r.ValidFrom, r => r.ValidTo);

        errors.AddRange(priceIndex.Errors);
        errors.AddRange(ruleIndex.Errors);

        return errors.Count > 0
            ? Result<InMemoryReferenceDataSnapshot>.Failure(errors)
            : Result<InMemoryReferenceDataSnapshot>.Success(new InMemoryReferenceDataSnapshot(
                snapshotId,
                version,
                currency,
                new InMemoryPriceListProvider(priceIndex.Value),
                new InMemoryRuleProvider(ruleIndex.Value)));
    }

    private static List<CalculationError> ValidateHeader(string snapshotId, string version, string currency)
    {
        var errors = new List<CalculationError>();
        AddIfBlank(snapshotId, "SnapshotId", errors);
        AddIfBlank(version, "Version", errors);
        AddIfBlank(currency, "Currency", errors);
        return errors;
    }

    private static void AddIfBlank(string value, string name, List<CalculationError> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(CalculationError.Configuration(ErrorCode.InvalidReferenceData, $"Snapshot {name} must not be empty."));
        }
    }
}
