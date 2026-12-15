namespace PaymentEngine.Abstractions;

/// <summary>Immutable, pre-loaded reference data. No I/O after construction.</summary>
public interface IReferenceDataSnapshot
{
    string SnapshotId { get; }

    string Version { get; }

    /// <summary>Single currency, e.g. "ILS".</summary>
    string Currency { get; }

    IPriceListProvider PriceLists { get; }

    IRuleProvider Rules { get; }
}
