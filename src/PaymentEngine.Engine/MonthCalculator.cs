using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal sealed class MonthCalculator
{
    private readonly ComponentRegistry _registry;

    public MonthCalculator(ComponentRegistry registry)
    {
        _registry = registry;
    }

    public MonthResult Calculate(
        CalculationRequest request,
        MonthSlice slice,
        IReferenceDataSnapshot snapshot,
        List<CalculationError> errors)
    {
        var lines = new List<ComponentResult>(_registry.ExecutionPlan.Count);
        var byCode = new Dictionary<string, ComponentResult>(StringComparer.Ordinal);

        foreach (var component in _registry.ExecutionPlan)
        {
            var result = Run(component, request, slice, snapshot, byCode, lines, errors);
            lines.Add(result);
            byCode[component.Code] = result;
        }

        var total = lines.Where(l => l.Status == ComponentStatus.Succeeded).Sum(l => l.Amount!.Value);
        return new MonthResult(slice, lines, total, lines.All(l => l.Status == ComponentStatus.Succeeded));
    }

    private static ComponentResult Run(
        IPaymentComponent component,
        CalculationRequest request,
        MonthSlice slice,
        IReferenceDataSnapshot snapshot,
        Dictionary<string, ComponentResult> byCode,
        List<ComponentResult> lines,
        List<CalculationError> errors)
    {
        var failedDependencies = component.DependsOn
            .Where(d => byCode[d].Status != ComponentStatus.Succeeded)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (failedDependencies.Count > 0)
        {
            errors.Add(CalculationError.Calculation(
                ErrorCode.DependencyFailed,
                $"'{component.Code}' skipped because dependency did not succeed: {string.Join(", ", failedDependencies)}.",
                component.Code,
                slice.Key));
            return NoAmount(component, slice, ComponentStatus.Skipped);
        }

        var context = new CalculationContext(request, slice, snapshot, component, byCode, lines);
        var outcome = Execute(component, context);

        if (outcome.IsFailure)
        {
            errors.AddRange(outcome.Errors.Select(e => e with
            {
                ComponentCode = e.ComponentCode ?? component.Code,
                Month = e.Month ?? slice.Key
            }));
            return NoAmount(component, slice, ComponentStatus.Failed);
        }

        var amount = outcome.Value;
        var rounded = MoneyRounding.Round(amount.RawAmount);
        var step = new CalculationStep(
            component.Code, slice.Key, amount.Formula, amount.Inputs, amount.Sources, amount.RawAmount, rounded);

        return new ComponentResult(
            component.Code, component.Layer, slice.Key, ComponentStatus.Succeeded, component.IsVatable, rounded, step);
    }

    private static Result<ComponentAmount> Execute(IPaymentComponent component, ICalculationContext context)
    {
        try
        {
            return component.Calculate(context)
                ?? Result<ComponentAmount>.Failure(CalculationError.Calculation(
                    ErrorCode.ComponentException, "Component returned null."));
        }
        catch (Exception ex)
        {
            return Result<ComponentAmount>.Failure(
                CalculationError.Calculation(ErrorCode.ComponentException, $"{ex.GetType().Name}: {ex.Message}"));
        }
    }

    private static ComponentResult NoAmount(IPaymentComponent component, MonthSlice slice, ComponentStatus status) =>
        new(component.Code, component.Layer, slice.Key, status, component.IsVatable, null, null);
}
