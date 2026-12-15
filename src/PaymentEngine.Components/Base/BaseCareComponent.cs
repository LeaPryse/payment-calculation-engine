using System.Globalization;
using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Components.Base;

public sealed class BaseCareComponent : IPaymentComponent
{
    public string Code => ComponentCodes.BaseCare;

    public int Layer => Layers.Base;

    public IReadOnlyList<string> DependsOn { get; } = [];

    public bool IsVatable => true;

    public IReadOnlyList<string> RequiredDataKeys { get; } = [DataKeys.SupportLevel];

    public Result<ComponentAmount> Calculate(ICalculationContext context)
    {
        if (!context.Request.Data.TryGet(DataKeys.SupportLevel, out var level))
        {
            return Result<ComponentAmount>.Failure(CalculationError.Calculation(
                ErrorCode.MissingDataKey, $"Data key '{DataKeys.SupportLevel}' is missing."));
        }

        var month = context.Month;
        var covered = context.ReferenceData.PriceLists.FindCovering(
            PriceListCodes.BaseCareRates, level, month.From, month.To);
        if (covered.IsFailure)
        {
            return Result<ComponentAmount>.Failure(covered.Errors);
        }

        var segments = covered.Value.Select(entry => ToSegment(entry, month)).ToList();
        var raw = segments.Sum(s => s.Rate * s.Days / month.DaysInMonth);

        var inputs = new Dictionary<string, string>
        {
            [DataKeys.SupportLevel] = level,
            ["CoveredDays"] = month.CoveredDays.ToString(CultureInfo.InvariantCulture),
            ["DaysInMonth"] = month.DaysInMonth.ToString(CultureInfo.InvariantCulture)
        };
        for (var i = 0; i < segments.Count; i++)
        {
            inputs[$"Rate[{i}]"] = Format(segments[i].Rate);
            inputs[$"Days[{i}]"] = segments[i].Days.ToString(CultureInfo.InvariantCulture);
        }

        var formula = string.Join(
            " + ",
            segments.Select(s => $"{Format(s.Rate)} × {s.Days.ToString(CultureInfo.InvariantCulture)} / {month.DaysInMonth.ToString(CultureInfo.InvariantCulture)}"));

        return Result<ComponentAmount>.Success(new ComponentAmount(
            raw, formula, inputs, covered.Value.Select(e => e.ToSource()).ToList()));
    }

    private static Segment ToSegment(PriceEntry entry, MonthSlice month)
    {
        var from = entry.ValidFrom > month.From ? entry.ValidFrom : month.From;
        var to = entry.ValidTo is { } validTo && validTo < month.To ? validTo : month.To;
        return new Segment(entry.Amount, to.DayNumber - from.DayNumber + 1);
    }

    private static string Format(decimal value) => value.ToString("0.00############################", CultureInfo.InvariantCulture);

    private readonly record struct Segment(decimal Rate, int Days);
}
