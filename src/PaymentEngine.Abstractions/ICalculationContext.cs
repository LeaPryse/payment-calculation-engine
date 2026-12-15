using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

/// <summary>Read-only view given to a component for one month.</summary>
public interface ICalculationContext
{
    CalculationRequest Request { get; }

    MonthSlice Month { get; }

    IReferenceDataSnapshot ReferenceData { get; }

    /// <summary>
    /// Rounded amount of a declared dependency for this month.
    /// Failure(UndeclaredDependency) if the code is not in the current component's DependsOn.
    /// Failure(DependencyFailed) if the dependency did not succeed (normally unreachable: the engine skips first).
    /// </summary>
    Result<decimal> GetAmount(string componentCode);

    /// <summary>
    /// All results (Succeeded/Failed/Skipped) of components in EARLIER layers for this month,
    /// in execution order. Intended for aggregate components such as Vat.
    /// </summary>
    IReadOnlyList<ComponentResult> PriorResults { get; }
}
