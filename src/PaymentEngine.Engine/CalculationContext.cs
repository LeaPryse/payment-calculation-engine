using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal sealed class CalculationContext : ICalculationContext
{
    private readonly IPaymentComponent _component;
    private readonly IReadOnlyDictionary<string, ComponentResult> _resultsByCode;

    public CalculationContext(
        CalculationRequest request,
        MonthSlice month,
        IReferenceDataSnapshot referenceData,
        IPaymentComponent component,
        IReadOnlyDictionary<string, ComponentResult> resultsByCode,
        IReadOnlyList<ComponentResult> orderedResults)
    {
        Request = request;
        Month = month;
        ReferenceData = referenceData;
        _component = component;
        _resultsByCode = resultsByCode;
        PriorResults = orderedResults.Where(r => r.Layer < component.Layer).ToArray();
    }

    public CalculationRequest Request { get; }

    public MonthSlice Month { get; }

    public IReferenceDataSnapshot ReferenceData { get; }

    public IReadOnlyList<ComponentResult> PriorResults { get; }

    public Result<decimal> GetAmount(string componentCode)
    {
        if (!_component.DependsOn.Contains(componentCode, StringComparer.Ordinal))
        {
            return Fail(ErrorCode.UndeclaredDependency, $"'{_component.Code}' reads '{componentCode}' without declaring it in DependsOn.");
        }

        return _resultsByCode.TryGetValue(componentCode, out var result)
            && result.Status == ComponentStatus.Succeeded
            && result.Amount is { } amount
                ? Result<decimal>.Success(amount)
                : Fail(ErrorCode.DependencyFailed, $"Dependency '{componentCode}' did not succeed.");
    }

    private Result<decimal> Fail(ErrorCode code, string message) =>
        Result<decimal>.Failure(CalculationError.Calculation(code, message, _component.Code, Month.Key));
}
