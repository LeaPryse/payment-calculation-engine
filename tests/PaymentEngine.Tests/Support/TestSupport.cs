using PaymentEngine.Abstractions;
using PaymentEngine.Components;
using PaymentEngine.Domain;
using PaymentEngine.Engine;

namespace PaymentEngine.Tests.Support;

/// <summary>Shorthand for building dates in tests.</summary>
internal static class Day
{
    public static DateOnly Of(int year, int month, int day) => new(year, month, day);
}

/// <summary>Builds an in-memory, immutable reference-data snapshot. No I/O.</summary>
internal sealed class SnapshotBuilder
{
    private readonly List<PriceEntry> _prices = [];
    private readonly List<RuleValue> _rules = [];

    public SnapshotBuilder WithPrice(
        string priceListCode,
        string key,
        decimal amount,
        DateOnly validFrom,
        DateOnly? validTo = null,
        string sourceId = "PL-1",
        string version = "v1")
    {
        _prices.Add(new PriceEntry(priceListCode, key, amount, validFrom, validTo, sourceId, version));
        return this;
    }

    public SnapshotBuilder WithBaseCareRate(string level, decimal amount, DateOnly validFrom, DateOnly? validTo = null) =>
        WithPrice(PriceListCodes.BaseCareRates, level, amount, validFrom, validTo, "BCR-1", "2025.1");

    public SnapshotBuilder WithRule(
        string ruleCode,
        string key,
        decimal value,
        DateOnly validFrom,
        DateOnly? validTo = null,
        string sourceId = "RL-1",
        string version = "v1")
    {
        _rules.Add(new RuleValue(ruleCode, key, value, validFrom, validTo, sourceId, version));
        return this;
    }

    public InMemoryReferenceDataSnapshot Build() =>
        InMemoryReferenceDataSnapshot.Create("snap-1", "2025.1", "ILS", _prices, _rules).Value;
}

internal static class Requests
{
    public const string DefaultLevel = "L3";

    public static CalculationRequest Create(
        DateOnly start, DateOnly end, string eventId = "E-1", IDictionary<string, string>? data = null)
    {
        var values = data is null
            ? new Dictionary<string, string> { [DataKeys.SupportLevel] = DefaultLevel }
            : new Dictionary<string, string>(data);
        return new CalculationRequest(eventId, start, end, new EventData(values));
    }

    public static string Json(string start, string end, string dataJson = "{\"SupportLevel\":\"L3\"}", string eventId = "E-1") =>
        $"{{\"EventId\":\"{eventId}\",\"StartDate\":\"{start}\",\"EndDate\":\"{end}\",\"Data\":{dataJson}}}";
}

/// <summary>Minimal context for unit-testing a single component without the engine.</summary>
internal sealed class TestContext : ICalculationContext
{
    public TestContext(CalculationRequest request, MonthSlice month, IReferenceDataSnapshot referenceData)
    {
        Request = request;
        Month = month;
        ReferenceData = referenceData;
    }

    public CalculationRequest Request { get; }

    public MonthSlice Month { get; }

    public IReferenceDataSnapshot ReferenceData { get; }

    public IReadOnlyList<ComponentResult> PriorResults { get; } = [];

    public Result<decimal> GetAmount(string componentCode) =>
        Result<decimal>.Failure(CalculationError.Calculation(ErrorCode.UndeclaredDependency, "not available in TestContext"));
}

internal static class Amounts
{
    public static Result<ComponentAmount> Ok(decimal raw, string formula = "fake") =>
        Result<ComponentAmount>.Success(new ComponentAmount(
            raw, formula, new Dictionary<string, string>(), Array.Empty<SourceReference>()));

    public static Result<ComponentAmount> Fail(ErrorCode code, string message = "fake failure") =>
        Result<ComponentAmount>.Failure(CalculationError.Calculation(code, message));
}

/// <summary>Configurable fake component. Counts calls so tests can prove a component was (not) executed.</summary>
internal sealed class FakeComponent : IPaymentComponent
{
    private readonly Func<ICalculationContext, Result<ComponentAmount>> _calculate;

    public FakeComponent(
        string code,
        int layer,
        Func<ICalculationContext, Result<ComponentAmount>> calculate,
        IEnumerable<string>? dependsOn = null,
        bool isVatable = true,
        IEnumerable<string>? requiredDataKeys = null)
    {
        Code = code;
        Layer = layer;
        _calculate = calculate;
        DependsOn = (dependsOn ?? []).ToArray();
        IsVatable = isVatable;
        RequiredDataKeys = (requiredDataKeys ?? []).ToArray();
    }

    public string Code { get; }

    public int Layer { get; }

    public IReadOnlyList<string> DependsOn { get; }

    public bool IsVatable { get; }

    public IReadOnlyList<string> RequiredDataKeys { get; }

    public int CallCount { get; private set; }

    public Result<ComponentAmount> Calculate(ICalculationContext context)
    {
        CallCount++;
        return _calculate(context);
    }

    /// <summary>Always returns the same raw amount.</summary>
    public static FakeComponent Fixed(
        string code, int layer, decimal raw, IEnumerable<string>? dependsOn = null, bool isVatable = true) =>
        new(code, layer, _ => Amounts.Ok(raw), dependsOn, isVatable);

    /// <summary>Always throws.</summary>
    public static FakeComponent Throwing(string code, int layer, string message = "boom", bool isVatable = true) =>
        new(code, layer, _ => throw new InvalidOperationException(message), null, isVatable);

    /// <summary>Reads one declared dependency and returns factor x its rounded amount (propagates failure).</summary>
    public static FakeComponent Scaled(string code, int layer, string dependency, decimal factor, bool isVatable = true) =>
        new(code, layer, ctx =>
        {
            var dep = ctx.GetAmount(dependency);
            return dep.IsFailure
                ? Result<ComponentAmount>.Failure(dep.Errors)
                : Amounts.Ok(dep.Value * factor, $"{factor} x {dependency}");
        }, [dependency], isVatable);

    /// <summary>Layer-3 style aggregate: rate x sum of vatable Succeeded prior lines; fails when a vatable line is missing.</summary>
    public static FakeComponent VatLike(string code = "Tax", decimal rate = 0.18m) =>
        new(code, Layers.Tax, ctx =>
        {
            if (ctx.PriorResults.Any(r => r.IsVatable && r.Status != ComponentStatus.Succeeded))
            {
                return Amounts.Fail(ErrorCode.UpstreamIncomplete, "a vatable line did not succeed");
            }

            var vatBase = ctx.PriorResults
                .Where(r => r.IsVatable && r.Status == ComponentStatus.Succeeded)
                .Sum(r => r.Amount!.Value);
            return Amounts.Ok(rate * vatBase, $"{rate} x {vatBase}");
        }, null, isVatable: false);
}

internal static class EngineFactory
{
    public static CalculationEngine Create(params IPaymentComponent[] components) =>
        new(ComponentRegistry.Create(components).Value);

    public static CalculationEngine Create(IEnumerable<IPaymentComponent> components) =>
        new(ComponentRegistry.Create(components).Value);

    public static ComponentResult Line(CalculationResult result, string code, int monthIndex = 0) =>
        result.Months[monthIndex].Lines.Single(l => l.ComponentCode == code);

    /// <summary>Deterministic text projection of a result, used to compare two results for equality.</summary>
    public static string Project(CalculationResult r) =>
        string.Join(
            "\n",
            new[] { $"{r.EventId}|{r.Status}|{r.Total}|{r.IsComplete}|{r.SnapshotId}|{r.SnapshotVersion}" }
                .Concat(r.Months.SelectMany(m => m.Lines.Select(l =>
                    $"{l.Month}|{l.ComponentCode}|{l.Layer}|{l.Status}|{l.Amount}|{l.Step?.Formula}|{l.Step?.RawAmount}")))
                .Concat(r.Errors.Select(e => $"{e.Code}|{e.Category}|{e.ComponentCode}|{e.Month}")));
}
