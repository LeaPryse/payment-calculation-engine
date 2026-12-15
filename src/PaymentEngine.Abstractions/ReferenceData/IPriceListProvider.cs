using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

public interface IPriceListProvider
{
    /// <summary>The single entry valid on <paramref name="date"/>, or Failure(MissingPrice).</summary>
    Result<PriceEntry> Find(string priceListCode, string key, DateOnly date);

    /// <summary>
    /// Entries that together cover every day of [from, to], ordered by ValidFrom.
    /// Failure(MissingPrice) if any day is uncovered. Used for mid-month price changes.
    /// </summary>
    Result<IReadOnlyList<PriceEntry>> FindCovering(string priceListCode, string key, DateOnly from, DateOnly to);
}
