using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal static class ExecutionPlanner
{
    public static Result<IReadOnlyList<IPaymentComponent>> Plan(IReadOnlyList<IPaymentComponent> components)
    {
        var plan = new List<IPaymentComponent>(components.Count);
        var errors = new List<CalculationError>();

        foreach (var layer in components.GroupBy(c => c.Layer).OrderBy(g => g.Key))
        {
            var sorted = SortLayer(layer.ToList(), out var leftover);
            plan.AddRange(sorted);

            if (leftover.Count > 0)
            {
                var codes = string.Join(", ", leftover.Select(c => c.Code).Order(StringComparer.Ordinal));
                errors.Add(CalculationError.Configuration(
                    ErrorCode.DependencyCycle, $"Dependency cycle among components in layer {layer.Key}: {codes}."));
            }
        }

        return errors.Count > 0
            ? Result<IReadOnlyList<IPaymentComponent>>.Failure(errors)
            : Result<IReadOnlyList<IPaymentComponent>>.Success(plan);
    }

    private static List<IPaymentComponent> SortLayer(List<IPaymentComponent> layer, out List<IPaymentComponent> leftover)
    {
        var byCode = layer.ToDictionary(c => c.Code, StringComparer.Ordinal);
        var pending = layer.ToDictionary(
            c => c.Code,
            c => c.DependsOn.Where(byCode.ContainsKey).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);

        var sorted = new List<IPaymentComponent>(layer.Count);
        while (true)
        {
            var next = pending
                .Where(p => p.Value.Count == 0)
                .Select(p => p.Key)
                .Order(StringComparer.Ordinal)
                .FirstOrDefault();

            if (next is null)
            {
                break;
            }

            sorted.Add(byCode[next]);
            pending.Remove(next);
            foreach (var dependencies in pending.Values)
            {
                dependencies.Remove(next);
            }
        }

        leftover = pending.Keys.Select(code => byCode[code]).ToList();
        return sorted;
    }
}
