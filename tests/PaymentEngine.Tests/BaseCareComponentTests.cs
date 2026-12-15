using System.Globalization;
using PaymentEngine.Abstractions;
using PaymentEngine.Components;
using PaymentEngine.Components.Base;
using PaymentEngine.Domain;
using PaymentEngine.Tests.Support;

namespace PaymentEngine.Tests;

public sealed class BaseCareComponentTests
{
    private const string Level = Requests.DefaultLevel;
    private const string Times = "×";

    private readonly BaseCareComponent _sut = new();

    private static Result<ComponentAmount> Run(
        BaseCareComponent sut, SnapshotBuilder snapshot, DateOnly from, DateOnly to, IDictionary<string, string>? data = null)
    {
        var request = Requests.Create(from, to, data: data);
        var month = new MonthSlice(from, to);
        return sut.Calculate(new TestContext(request, month, snapshot.Build()));
    }

    [Fact]
    [Trait("TestId", "BC-01")]
    public void Calculate_FullMonth_ReturnsFullRate()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1));

        var result = Run(_sut, snapshot, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        Assert.True(result.IsSuccess);
        Assert.Equal(3000m, result.Value.RawAmount);
        Assert.Equal($"3000.00 {Times} 31 / 31", result.Value.Formula);
    }

    [Fact]
    [Trait("TestId", "BC-02")]
    public void Calculate_PartialMonth_ProratesByDays()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1));

        var result = Run(_sut, snapshot, Day.Of(2025, 4, 1), Day.Of(2025, 4, 15));

        Assert.True(result.IsSuccess);
        Assert.Equal(1500m, result.Value.RawAmount);
        Assert.Equal($"3000.00 {Times} 15 / 30", result.Value.Formula);
        Assert.Equal("15", result.Value.Inputs["CoveredDays"]);
        Assert.Equal("30", result.Value.Inputs["DaysInMonth"]);
    }

    [Fact]
    [Trait("TestId", "BC-03")]
    public void Calculate_FebruaryNonLeapFourteenDays_ReturnsExactlyHalf()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1));

        var result = Run(_sut, snapshot, Day.Of(2025, 2, 1), Day.Of(2025, 2, 14));

        Assert.Equal(1500m, result.Value.RawAmount);
    }

    [Fact]
    [Trait("TestId", "BC-04")]
    public void Calculate_LeapFebruaryFullMonth_ReturnsFullRate()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 2900m, Day.Of(2024, 1, 1));

        var result = Run(_sut, snapshot, Day.Of(2024, 2, 1), Day.Of(2024, 2, 29));

        Assert.Equal(2900m, result.Value.RawAmount);
        Assert.Equal("29", result.Value.Inputs["DaysInMonth"]);
    }

    [Fact]
    [Trait("TestId", "BC-05")]
    public void Calculate_PriceChangesMidMonth_SplitsByEffectiveDates()
    {
        var snapshot = new SnapshotBuilder()
            .WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1), Day.Of(2025, 1, 10))
            .WithBaseCareRate(Level, 3100m, Day.Of(2025, 1, 11));

        var result = Run(_sut, snapshot, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        Assert.True(result.IsSuccess);
        var expectedRaw = 3000m * 10m / 31m + 3100m * 21m / 31m;
        Assert.Equal(expectedRaw, result.Value.RawAmount);
        Assert.Equal(3067.74m, MoneyRounding.Round(result.Value.RawAmount));
        Assert.Equal($"3000.00 {Times} 10 / 31 + 3100.00 {Times} 21 / 31", result.Value.Formula);
        Assert.Equal(2, result.Value.Sources.Count);
        Assert.Equal("10", result.Value.Inputs["Days[0]"]);
        Assert.Equal("21", result.Value.Inputs["Days[1]"]);
    }

    [Fact]
    [Trait("TestId", "BC-06")]
    public void Calculate_NoPriceForSupportLevel_ReturnsMissingPriceFailure()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate("OtherLevel", 3000m, Day.Of(2025, 1, 1));

        var result = Run(_sut, snapshot, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCode.MissingPrice, Assert.Single(result.Errors).Code);
    }

    [Fact]
    [Trait("TestId", "BC-07")]
    public void Calculate_PriceStartsAfterSliceStart_ReturnsMissingPriceFailure()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 10));

        var result = Run(_sut, snapshot, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCode.MissingPrice, result.Errors[0].Code);
    }

    [Fact]
    [Trait("TestId", "BC-08")]
    public void Calculate_Success_ReturnsTraceWithInputsAndSource()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1), Day.Of(2025, 12, 31));

        var result = Run(_sut, snapshot, Day.Of(2025, 4, 1), Day.Of(2025, 4, 15));

        var amount = result.Value;
        Assert.Equal(Level, amount.Inputs[DataKeys.SupportLevel]);
        Assert.Equal("3000.00", amount.Inputs["Rate[0]"]);
        Assert.Equal("15", amount.Inputs["Days[0]"]);
        var source = Assert.Single(amount.Sources);
        Assert.Equal("PriceList", source.SourceType);
        Assert.Equal("BCR-1", source.SourceId);
        Assert.Equal(Level, source.Key);
        Assert.Equal("2025.1", source.Version);
        Assert.Equal(Day.Of(2025, 1, 1), source.ValidFrom);
        Assert.Equal(Day.Of(2025, 12, 31), source.ValidTo);
    }

    [Fact]
    [Trait("TestId", "BC-09")]
    public void Calculate_TraceInputs_RecalculateToRawAmount()
    {
        var snapshot = new SnapshotBuilder()
            .WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1), Day.Of(2025, 1, 10))
            .WithBaseCareRate(Level, 3100m, Day.Of(2025, 1, 11));

        var amount = Run(_sut, snapshot, Day.Of(2025, 1, 5), Day.Of(2025, 1, 31)).Value;

        var daysInMonth = int.Parse(amount.Inputs["DaysInMonth"], CultureInfo.InvariantCulture);
        var recalculated = 0m;
        for (var i = 0; amount.Inputs.ContainsKey($"Rate[{i}]"); i++)
        {
            var rate = decimal.Parse(amount.Inputs[$"Rate[{i}]"], CultureInfo.InvariantCulture);
            var days = int.Parse(amount.Inputs[$"Days[{i}]"], CultureInfo.InvariantCulture);
            recalculated += rate * days / daysInMonth;
        }

        Assert.Equal(amount.RawAmount, recalculated);
        Assert.Equal(27, int.Parse(amount.Inputs["CoveredDays"], CultureInfo.InvariantCulture));
    }

    [Fact]
    [Trait("TestId", "BC-10")]
    public void Calculate_MissingSupportLevelKey_ReturnsMissingDataKeyFailure()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1));

        var result = Run(_sut, snapshot, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31), new Dictionary<string, string>());

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCode.MissingDataKey, result.Errors[0].Code);
    }

    [Fact]
    [Trait("TestId", "BC-11")]
    public void Calculate_PriceValidToEqualsLastDayOfSlice_IncludesBoundaryDay()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, 3000m, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        var result = Run(_sut, snapshot, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        Assert.True(result.IsSuccess);
        Assert.Equal(3000m, result.Value.RawAmount);
    }

    [Fact]
    [Trait("TestId", "BC-12")]
    public void Properties_DefaultInstance_MatchContract()
    {
        Assert.Equal("BaseCare", _sut.Code);
        Assert.Equal(Layers.Base, _sut.Layer);
        Assert.Empty(_sut.DependsOn);
        Assert.True(_sut.IsVatable);
        Assert.Equal([DataKeys.SupportLevel], _sut.RequiredDataKeys);
    }

    [Fact]
    [Trait("TestId", "BC-14")]
    public void Calculate_RateWithMoreThanFiveDecimals_TraceKeepsFullPrecisionAndRecalculatesToRaw()
    {
        const decimal rate = 1234.5678912m;
        var snapshot = new SnapshotBuilder().WithBaseCareRate(Level, rate, Day.Of(2025, 1, 1));

        var amount = Run(_sut, snapshot, Day.Of(2025, 4, 1), Day.Of(2025, 4, 7)).Value;

        Assert.Equal("1234.5678912", amount.Inputs["Rate[0]"]);
        var days = int.Parse(amount.Inputs["Days[0]"], CultureInfo.InvariantCulture);
        var daysInMonth = int.Parse(amount.Inputs["DaysInMonth"], CultureInfo.InvariantCulture);
        var parsedRate = decimal.Parse(amount.Inputs["Rate[0]"], CultureInfo.InvariantCulture);
        Assert.Equal(amount.RawAmount, parsedRate * days / daysInMonth);
        Assert.Contains("1234.5678912", amount.Formula);
    }

    [Fact(Skip = "TODO: P2 - three price segments inside one month are summed unrounded")]
    [Trait("TestId", "BC-13")]
    public void Calculate_ThreePriceSegmentsInOneMonth_SumsAllSegments() { }
}
