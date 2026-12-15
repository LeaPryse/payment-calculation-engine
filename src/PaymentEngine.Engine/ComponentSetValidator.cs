using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal static class ComponentSetValidator
{
    public static List<CalculationError> Validate(IReadOnlyList<IPaymentComponent> components)
    {
        var errors = new List<CalculationError>();
        var byCode = new Dictionary<string, IPaymentComponent>(StringComparer.Ordinal);

        foreach (var component in components)
        {
            if (!IsStructurallyValid(component, errors))
            {
                continue;
            }

            if (!byCode.TryAdd(component.Code, component))
            {
                errors.Add(CalculationError.Configuration(
                    ErrorCode.DuplicateComponent, $"Component code '{component.Code}' is registered more than once.", component.Code));
            }
        }

        foreach (var component in byCode.Values)
        {
            ValidateDependencies(component, byCode, errors);
        }

        return errors;
    }

    private static bool IsStructurallyValid(IPaymentComponent component, List<CalculationError> errors)
    {
        var valid = true;

        if (string.IsNullOrWhiteSpace(component.Code))
        {
            errors.Add(CalculationError.Configuration(ErrorCode.InvalidComponent, "A component has an empty Code."));
            return false;
        }

        if (component.Layer < 1)
        {
            errors.Add(CalculationError.Configuration(
                ErrorCode.InvalidLayer, $"Component '{component.Code}' has Layer {component.Layer}; it must be >= 1.", component.Code));
            valid = false;
        }

        if (component.DependsOn is null)
        {
            errors.Add(CalculationError.Configuration(
                ErrorCode.InvalidComponent, $"Component '{component.Code}' has null DependsOn.", component.Code));
            valid = false;
        }

        if (component.RequiredDataKeys is null)
        {
            errors.Add(CalculationError.Configuration(
                ErrorCode.InvalidComponent, $"Component '{component.Code}' has null RequiredDataKeys.", component.Code));
            valid = false;
        }

        return valid;
    }

    private static void ValidateDependencies(
        IPaymentComponent component, Dictionary<string, IPaymentComponent> byCode, List<CalculationError> errors)
    {
        foreach (var dependency in component.DependsOn.Distinct(StringComparer.Ordinal))
        {
            if (!byCode.TryGetValue(dependency, out var target))
            {
                errors.Add(CalculationError.Configuration(
                    ErrorCode.UnknownDependency,
                    $"Component '{component.Code}' depends on unknown component '{dependency}'.",
                    component.Code));
            }
            else if (target.Layer > component.Layer)
            {
                errors.Add(CalculationError.Configuration(
                    ErrorCode.DependencyInLaterLayer,
                    $"Component '{component.Code}' (layer {component.Layer}) depends on '{dependency}' in later layer {target.Layer}.",
                    component.Code));
            }
        }
    }
}
