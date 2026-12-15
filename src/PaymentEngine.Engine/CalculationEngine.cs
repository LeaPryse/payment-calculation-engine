using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

public sealed class CalculationEngine
{
    private readonly ComponentRegistry _registry;
    private readonly MonthCalculator _monthCalculator;

    public CalculationEngine(ComponentRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _monthCalculator = new MonthCalculator(registry);
    }

    public CalculationResult Calculate(string eventJson, IReferenceDataSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var parsed = EventJsonParser.Parse(eventJson);
        return parsed.IsFailure
            ? Rejected(null, snapshot, parsed.Errors)
            : Calculate(parsed.Value, snapshot);
    }

    public CalculationResult Calculate(CalculationRequest request, IReferenceDataSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(snapshot);

        var validationErrors = RequestValidator.Validate(request, _registry.RequiredDataKeys);
        if (validationErrors.Count > 0)
        {
            return Rejected(request.EventId, snapshot, validationErrors);
        }

        var errors = new List<CalculationError>();
        var months = MonthSplitter.Split(request.StartDate, request.EndDate)
            .Select(slice => _monthCalculator.Calculate(request, slice, snapshot, errors))
            .ToList();

        var status = months.All(m => m.IsComplete) ? CalculationStatus.Completed : CalculationStatus.Partial;
        return new CalculationResult(
            request.EventId,
            status,
            snapshot.SnapshotId,
            snapshot.Version,
            snapshot.Currency,
            months,
            months.Sum(m => m.Total),
            status == CalculationStatus.Completed,
            errors);
    }

    private static CalculationResult Rejected(
        string? eventId, IReferenceDataSnapshot snapshot, IReadOnlyList<CalculationError> errors) =>
        new(
            eventId,
            CalculationStatus.Rejected,
            snapshot.SnapshotId,
            snapshot.Version,
            snapshot.Currency,
            Array.Empty<MonthResult>(),
            0m,
            false,
            errors);
}
