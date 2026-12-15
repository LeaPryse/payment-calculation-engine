using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

/// <summary>
/// One payment line. Implementations must be stateless, pure and deterministic:
/// no I/O, no clock, no randomness. All data comes from the context.
/// </summary>
public interface IPaymentComponent
{
    /// <summary>Unique, stable code, e.g. "BaseCare". Used in traces, errors and DependsOn.</summary>
    string Code { get; }

    /// <summary>Execution layer (&gt;= 1). See <see cref="Layers"/>.</summary>
    int Layer { get; }

    /// <summary>
    /// Codes this component reads via <see cref="ICalculationContext.GetAmount"/>. Each code must be in the same
    /// or an earlier layer, and there must be no cycles. Validated at registry creation.
    /// </summary>
    IReadOnlyList<string> DependsOn { get; }

    /// <summary>Whether this line is part of the VAT base.</summary>
    bool IsVatable { get; }

    /// <summary>Data keys that must be present in the event. Checked before calculation; missing means the event is rejected.</summary>
    IReadOnlyList<string> RequiredDataKeys { get; }

    /// <summary>Calculates the raw amount for the context month. Return Failure for business errors; do not throw.</summary>
    Result<ComponentAmount> Calculate(ICalculationContext context);
}
