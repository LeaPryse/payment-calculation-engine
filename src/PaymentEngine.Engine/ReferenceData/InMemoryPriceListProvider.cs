using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal sealed class InMemoryPriceListProvider : IPriceListProvider
{
    private readonly EffectiveDatedIndex<PriceEntry> _index;

    public InMemoryPriceListProvider(EffectiveDatedIndex<PriceEntry> index)
    {
        _index = index;
    }

    public Result<PriceEntry> Find(string priceListCode, string key, DateOnly date) =>
        _index.Find(priceListCode, key, date) is { } entry
            ? Result<PriceEntry>.Success(entry)
            : Result<PriceEntry>.Failure(Missing(priceListCode, key, $"on {date:yyyy-MM-dd}"));

    public Result<IReadOnlyList<PriceEntry>> FindCovering(string priceListCode, string key, DateOnly from, DateOnly to) =>
        _index.FindCovering(priceListCode, key, from, to) is { } entries
            ? Result<IReadOnlyList<PriceEntry>>.Success(entries)
            : Result<IReadOnlyList<PriceEntry>>.Failure(
                Missing(priceListCode, key, $"for every day of {from:yyyy-MM-dd}..{to:yyyy-MM-dd}"));

    private static CalculationError Missing(string priceListCode, string key, string when) =>
        CalculationError.Calculation(ErrorCode.MissingPrice, $"No price in list '{priceListCode}' for key '{key}' {when}.");
}
