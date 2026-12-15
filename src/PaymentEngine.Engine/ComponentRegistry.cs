using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

public sealed class ComponentRegistry
{
    private ComponentRegistry(IReadOnlyList<IPaymentComponent> plan)
    {
        ExecutionPlan = plan;
        RequiredDataKeys = plan
            .SelectMany(c => c.RequiredDataKeys)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Deterministic execution order: Layer asc, then topological order of same-layer DependsOn, ties by Code (ordinal).</summary>
    public IReadOnlyList<IPaymentComponent> ExecutionPlan { get; }

    /// <summary>Union of all components' RequiredDataKeys.</summary>
    public IReadOnlyCollection<string> RequiredDataKeys { get; }

    /// <summary>Validates and orders components. Failure carries Configuration errors.</summary>
    public static Result<ComponentRegistry> Create(IEnumerable<IPaymentComponent> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        var list = components.ToList();
        if (list.Any(c => c is null))
        {
            throw new ArgumentException("Component list must not contain null elements.", nameof(components));
        }

        var errors = ComponentSetValidator.Validate(list);
        if (errors.Count > 0)
        {
            return Result<ComponentRegistry>.Failure(errors);
        }

        var plan = ExecutionPlanner.Plan(list);
        return plan.IsFailure
            ? Result<ComponentRegistry>.Failure(plan.Errors)
            : Result<ComponentRegistry>.Success(new ComponentRegistry(plan.Value));
    }
}
