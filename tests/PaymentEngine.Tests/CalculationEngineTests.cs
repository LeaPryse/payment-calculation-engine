using PaymentEngine.Abstractions;
using PaymentEngine.Components;
using PaymentEngine.Components.Base;
using PaymentEngine.Domain;
using PaymentEngine.Engine;
using PaymentEngine.Tests.Support;
using static PaymentEngine.Tests.Support.EngineFactory;

namespace PaymentEngine.Tests;

public sealed class CalculationEngineTests
{
    private static InMemoryReferenceDataSnapshot Snapshot() => new SnapshotBuilder().Build();

    private static CalculationRequest Request(DateOnly start, DateOnly end) => Requests.Create(start, end);

    private static CalculationRequest January => Request(Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

    // ---------------------------------------------------------------- happy path

    [Fact]
    [Trait("TestId", "ENG-01")]
    public void Calculate_FakeComponentsOneMonth_ReturnsCompletedWithLinesAndTotal()
    {
        var engine = Create(
            FakeComponent.Fixed("Alpha", Layers.Base, 100m),
            FakeComponent.Fixed("Beta", Layers.Base, 50m),
            FakeComponent.Scaled("Offset", Layers.Offsets, "Alpha", -0.5m),
            FakeComponent.VatLike());

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(CalculationStatus.Completed, result.Status);
        Assert.True(result.IsComplete);
        Assert.Empty(result.Errors);
        var month = Assert.Single(result.Months);
        Assert.Equal(["Alpha", "Beta", "Offset", "Tax"], month.Lines.Select(l => l.ComponentCode));
        Assert.Equal([100m, 50m, -50m, 18m], month.Lines.Select(l => l.Amount!.Value));
        Assert.All(month.Lines, l => Assert.Equal(ComponentStatus.Succeeded, l.Status));
        Assert.Equal(118m, month.Total);
        Assert.Equal(118m, result.Total);
        Assert.True(month.IsComplete);
    }

    [Fact]
    [Trait("TestId", "ENG-02")]
    public void Calculate_MultiMonthPeriod_ReturnsOneMonthResultPerSlice()
    {
        var engine = Create(FakeComponent.Fixed("Alpha", Layers.Base, 10m));

        var result = engine.Calculate(Request(Day.Of(2025, 1, 15), Day.Of(2025, 3, 10)), Snapshot());

        Assert.Equal(["2025-01", "2025-02", "2025-03"], result.Months.Select(m => m.Month.Key));
        Assert.Equal(30m, result.Total);
        Assert.Equal(CalculationStatus.Completed, result.Status);
    }

    [Fact]
    [Trait("TestId", "ENG-03")]
    public void Calculate_RawAmountWithManyDecimals_RoundsOnceAwayFromZero()
    {
        var engine = Create(
            FakeComponent.Fixed("Alpha", Layers.Base, 0.125m),
            FakeComponent.Fixed("Beta", Layers.Base, -0.125m));

        var result = engine.Calculate(January, Snapshot());

        var alpha = Line(result, "Alpha");
        Assert.Equal(0.13m, alpha.Amount);
        Assert.Equal(0.125m, alpha.Step!.RawAmount);
        Assert.Equal(0.13m, alpha.Step.RoundedAmount);
        Assert.Equal(-0.13m, Line(result, "Beta").Amount);
        Assert.Equal(0m, result.Total);
    }

    [Fact]
    [Trait("TestId", "ENG-08")]
    public void Calculate_DownstreamComponents_ReadRoundedAmounts()
    {
        var engine = Create(
            FakeComponent.Fixed("Alpha", Layers.Base, 0.125m),
            FakeComponent.Scaled("Child", Layers.Offsets, "Alpha", 100m),
            FakeComponent.VatLike("Tax", 1m));

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(13.00m, Line(result, "Child").Step!.RawAmount);
        Assert.Equal(13.13m, Line(result, "Tax").Amount);
    }

    [Fact]
    [Trait("TestId", "ENG-07")]
    public void Calculate_LaterLayerComponent_SeesOnlyEarlierLayerResults()
    {
        IReadOnlyList<string>? seen = null;
        var spy = new FakeComponent("Spy", Layers.Offsets, ctx =>
        {
            seen = ctx.PriorResults.Select(r => r.ComponentCode).ToList();
            return Amounts.Ok(0m);
        });
        var engine = Create(
            FakeComponent.Fixed("Alpha", Layers.Base, 1m),
            FakeComponent.Fixed("Peer", Layers.Offsets, 2m),
            FakeComponent.Fixed("Late", Layers.Tax, 3m),
            spy);

        engine.Calculate(January, Snapshot());

        Assert.Equal(["Alpha"], seen);
    }

    [Fact]
    [Trait("TestId", "ENG-16")]
    public void Calculate_Result_EchoesEventIdAndSnapshotMetadata()
    {
        var engine = Create(FakeComponent.Fixed("Alpha", Layers.Base, 1m));

        var result = engine.Calculate(Requests.Create(Day.Of(2025, 1, 1), Day.Of(2025, 1, 31), eventId: "EVT-42"), Snapshot());

        Assert.Equal("EVT-42", result.EventId);
        Assert.Equal("snap-1", result.SnapshotId);
        Assert.Equal("2025.1", result.SnapshotVersion);
        Assert.Equal("ILS", result.Currency);
    }

    [Fact]
    [Trait("TestId", "ENG-20")]
    public void Calculate_NegativeNetTotal_IsReportedWithoutClamping()
    {
        var engine = Create(FakeComponent.Fixed("Alpha", Layers.Base, 10m), FakeComponent.Fixed("Credit", Layers.Offsets, -60m));

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(-50m, result.Total);
        Assert.Equal(CalculationStatus.Completed, result.Status);
    }

    // ---------------------------------------------------------------- failure paths

    [Fact]
    [Trait("TestId", "ENG-04")]
    public void Calculate_ComponentThrows_CapturesErrorAndSkipsDependents()
    {
        var dependent = FakeComponent.Fixed("Dependent", Layers.Offsets, 5m, dependsOn: ["Boom"]);
        var engine = Create(
            FakeComponent.Throwing("Boom", Layers.Base, "kaboom"),
            FakeComponent.Fixed("Steady", Layers.Base, 40m),
            dependent);

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(CalculationStatus.Partial, result.Status);
        Assert.False(result.IsComplete);
        Assert.False(result.Months[0].IsComplete);

        var boom = Line(result, "Boom");
        Assert.Equal(ComponentStatus.Failed, boom.Status);
        Assert.Null(boom.Amount);
        Assert.Null(boom.Step);

        var skipped = Line(result, "Dependent");
        Assert.Equal(ComponentStatus.Skipped, skipped.Status);
        Assert.Null(skipped.Amount);
        Assert.Equal(0, dependent.CallCount);

        Assert.Equal(ComponentStatus.Succeeded, Line(result, "Steady").Status);
        Assert.Equal(40m, result.Total);

        var exception = Assert.Single(result.Errors, e => e.Code == ErrorCode.ComponentException);
        Assert.Equal("Boom", exception.ComponentCode);
        Assert.Equal("2025-01", exception.Month);
        Assert.Equal(ErrorCategory.Calculation, exception.Category);
        Assert.Contains("kaboom", exception.Message);

        var dependencyError = Assert.Single(result.Errors, e => e.Code == ErrorCode.DependencyFailed);
        Assert.Equal("Dependent", dependencyError.ComponentCode);
        Assert.Equal("2025-01", dependencyError.Month);
    }

    [Fact]
    [Trait("TestId", "ENG-05")]
    public void Calculate_ComponentReturnsFailure_StampsComponentAndMonth()
    {
        var engine = Create(new FakeComponent("Alpha", Layers.Base, _ => Amounts.Fail(ErrorCode.MissingRule)));

        var result = engine.Calculate(January, Snapshot());

        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorCode.MissingRule, error.Code);
        Assert.Equal("Alpha", error.ComponentCode);
        Assert.Equal("2025-01", error.Month);
        Assert.Equal(ComponentStatus.Failed, Line(result, "Alpha").Status);
        Assert.Equal(CalculationStatus.Partial, result.Status);
        Assert.Equal(0m, result.Total);
    }

    [Fact]
    [Trait("TestId", "ENG-18")]
    public void Calculate_FailedComponent_SkipsDependentsTransitively()
    {
        var engine = Create(
            FakeComponent.Throwing("A", Layers.Base),
            FakeComponent.Fixed("B", Layers.Offsets, 1m, dependsOn: ["A"]),
            FakeComponent.Fixed("C", Layers.Tax, 1m, dependsOn: ["B"]));

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(ComponentStatus.Skipped, Line(result, "B").Status);
        Assert.Equal(ComponentStatus.Skipped, Line(result, "C").Status);
        Assert.Equal(2, result.Errors.Count(e => e.Code == ErrorCode.DependencyFailed));
    }

    [Fact]
    [Trait("TestId", "ENG-06")]
    public void Calculate_BaseCareMissingPrice_SkipsDependentsAndFailsAggregate()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate("OtherLevel", 1000m, Day.Of(2025, 1, 1)).Build();
        var engine = Create(
            new BaseCareComponent(),
            FakeComponent.Fixed("Maint", Layers.Base, 200m),
            FakeComponent.Scaled("Offset", Layers.Offsets, ComponentCodes.BaseCare, -0.2m),
            FakeComponent.VatLike());

        var result = engine.Calculate(January, snapshot);

        Assert.Equal(CalculationStatus.Partial, result.Status);
        Assert.Equal(ComponentStatus.Failed, Line(result, "BaseCare").Status);
        Assert.Equal(ComponentStatus.Succeeded, Line(result, "Maint").Status);
        Assert.Equal(ComponentStatus.Skipped, Line(result, "Offset").Status);
        Assert.Equal(ComponentStatus.Failed, Line(result, "Tax").Status);
        Assert.Equal(200m, result.Total);

        var missing = Assert.Single(result.Errors, e => e.Code == ErrorCode.MissingPrice);
        Assert.Equal("BaseCare", missing.ComponentCode);
        Assert.Equal("2025-01", missing.Month);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.UpstreamIncomplete && e.ComponentCode == "Tax");
        Assert.Null(Line(result, "BaseCare").Amount);
    }

    [Fact]
    [Trait("TestId", "ENG-15")]
    public void Calculate_FailureInOneMonth_OtherMonthsStillCalculated()
    {
        var flaky = new FakeComponent("Flaky", Layers.Base, ctx =>
            ctx.Month.Month == 2 ? throw new InvalidOperationException("feb") : Amounts.Ok(10m));
        var engine = Create(flaky);

        var result = engine.Calculate(Request(Day.Of(2025, 1, 1), Day.Of(2025, 3, 31)), Snapshot());

        Assert.Equal([true, false, true], result.Months.Select(m => m.IsComplete));
        Assert.Equal(CalculationStatus.Partial, result.Status);
        Assert.Equal(20m, result.Total);
        Assert.Equal("2025-02", Assert.Single(result.Errors).Month);
    }

    [Fact]
    [Trait("TestId", "ENG-17")]
    public void Calculate_UndeclaredDependencyRead_FailsWithUndeclaredDependency()
    {
        var sneaky = new FakeComponent("Sneaky", Layers.Offsets, ctx =>
        {
            var read = ctx.GetAmount("Alpha");
            return read.IsFailure ? Result<ComponentAmount>.Failure(read.Errors) : Amounts.Ok(read.Value);
        });
        var engine = Create(FakeComponent.Fixed("Alpha", Layers.Base, 10m), sneaky);

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(ErrorCode.UndeclaredDependency, Assert.Single(result.Errors).Code);
        Assert.Equal(ComponentStatus.Failed, Line(result, "Sneaky").Status);
    }

    // ---------------------------------------------------------------- determinism

    [Fact]
    [Trait("TestId", "ENG-09")]
    public void Calculate_RegistrationOrderShuffled_ReturnsIdenticalResult()
    {
        IPaymentComponent[] Build() =>
        [
            FakeComponent.Fixed("Alpha", Layers.Base, 100m),
            FakeComponent.Fixed("Beta", Layers.Base, 33.333m),
            FakeComponent.Scaled("Offset", Layers.Offsets, "Alpha", -0.2m),
            FakeComponent.Scaled("Cap", Layers.Offsets, "Offset", 0.5m),
            FakeComponent.VatLike()
        ];

        var forward = Create(Build()).Calculate(January, Snapshot());
        var reversed = Create(Build().Reverse()).Calculate(January, Snapshot());

        Assert.Equal(Project(forward), Project(reversed));
    }

    [Fact]
    [Trait("TestId", "ENG-10")]
    public void Calculate_SameInputTwice_ReturnsIdenticalResult()
    {
        var engine = Create(FakeComponent.Fixed("Alpha", Layers.Base, 12.345m), FakeComponent.VatLike());
        var request = Request(Day.Of(2025, 1, 20), Day.Of(2025, 2, 10));
        var snapshot = Snapshot();

        Assert.Equal(Project(engine.Calculate(request, snapshot)), Project(engine.Calculate(request, snapshot)));
    }

    // ---------------------------------------------------------------- input rejection

    [Fact]
    [Trait("TestId", "ENG-11")]
    public void Calculate_InvalidJson_ReturnsRejectedWithoutMonths()
    {
        var engine = Create(new BaseCareComponent());

        var result = engine.Calculate("{ not json", Snapshot());

        Assert.Equal(CalculationStatus.Rejected, result.Status);
        Assert.Null(result.EventId);
        Assert.Empty(result.Months);
        Assert.Equal(0m, result.Total);
        Assert.False(result.IsComplete);
        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorCode.InvalidJson, error.Code);
        Assert.Equal(ErrorCategory.Validation, error.Category);
    }

    [Fact]
    [Trait("TestId", "ENG-12")]
    public void Calculate_StartAfterEnd_ReturnsRejectedWithInvalidPeriod()
    {
        var engine = Create(new BaseCareComponent());

        var result = engine.Calculate(Requests.Json("2025-02-01", "2025-01-31"), Snapshot());

        Assert.Equal(CalculationStatus.Rejected, result.Status);
        Assert.Equal("E-1", result.EventId);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.InvalidPeriod);
        Assert.Empty(result.Months);
    }

    [Fact]
    [Trait("TestId", "ENG-13")]
    public void Calculate_MissingRequiredDataKey_ReturnsRejectedWithMissingDataKey()
    {
        var engine = Create(new BaseCareComponent());

        var result = engine.Calculate(Requests.Json("2025-01-01", "2025-01-31", "{}"), Snapshot());

        Assert.Equal(CalculationStatus.Rejected, result.Status);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.MissingDataKey);
        Assert.Empty(result.Months);
    }

    [Fact]
    [Trait("TestId", "ENG-14")]
    public void Calculate_UnknownDataKeys_AreIgnored()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate("L3", 3000m, Day.Of(2025, 1, 1)).Build();
        var engine = Create(new BaseCareComponent());

        var result = engine.Calculate(
            Requests.Json("2025-01-01", "2025-01-31", "{\"SupportLevel\":\"L3\",\"Unknown\":{\"a\":1},\"Flag\":true}"),
            snapshot);

        Assert.Equal(CalculationStatus.Completed, result.Status);
        Assert.Equal(3000m, result.Total);
    }

    // ---------------------------------------------------------------- transparency

    [Fact]
    [Trait("TestId", "TRC-01")]
    public void Calculate_SucceededLines_HaveTraceStepMatchingAmount()
    {
        var engine = Create(
            FakeComponent.Fixed("Alpha", Layers.Base, 100.005m),
            FakeComponent.Scaled("Offset", Layers.Offsets, "Alpha", -0.2m));

        var result = engine.Calculate(January, Snapshot());

        foreach (var line in result.Months[0].Lines)
        {
            Assert.NotNull(line.Step);
            Assert.Equal(line.ComponentCode, line.Step!.ComponentCode);
            Assert.Equal("2025-01", line.Step.Month);
            Assert.Equal(line.Amount, line.Step.RoundedAmount);
            Assert.Equal(MoneyRounding.Round(line.Step.RawAmount), line.Step.RoundedAmount);
            Assert.False(string.IsNullOrWhiteSpace(line.Step.Formula));
        }
    }

    [Fact]
    [Trait("TestId", "TRC-02")]
    public void Calculate_Totals_EqualSumOfSucceededLinesPerMonthAndEvent()
    {
        var engine = Create(
            FakeComponent.Fixed("Alpha", Layers.Base, 33.335m),
            FakeComponent.Scaled("Offset", Layers.Offsets, "Alpha", -0.333m),
            FakeComponent.VatLike());

        var result = engine.Calculate(Request(Day.Of(2024, 12, 15), Day.Of(2025, 2, 10)), Snapshot());

        foreach (var month in result.Months)
        {
            Assert.Equal(month.Lines.Where(l => l.Status == ComponentStatus.Succeeded).Sum(l => l.Amount!.Value), month.Total);
        }

        Assert.Equal(result.Months.Sum(m => m.Total), result.Total);
    }

    [Fact]
    [Trait("TestId", "TRC-03")]
    public void Calculate_BaseCarePartialMonth_TraceHasComponentMonthFormulaInputsAndSources()
    {
        var snapshot = new SnapshotBuilder().WithBaseCareRate("L3", 3000m, Day.Of(2025, 1, 1)).Build();
        var engine = Create(new BaseCareComponent());

        var result = engine.Calculate(Requests.Json("2025-01-10", "2025-01-31"), snapshot);

        var step = Line(result, "BaseCare").Step!;
        Assert.Equal("BaseCare", step.ComponentCode);
        Assert.Equal("2025-01", step.Month);
        Assert.Equal("3000.00 × 22 / 31", step.Formula);
        Assert.Equal("L3", step.Inputs["SupportLevel"]);
        Assert.Equal("22", step.Inputs["CoveredDays"]);
        Assert.Equal(3000m * 22m / 31m, step.RawAmount);
        Assert.Equal(2129.03m, step.RoundedAmount);
        var source = Assert.Single(step.Sources);
        Assert.Equal("BCR-1", source.SourceId);
        Assert.Equal("2025.1", source.Version);
        Assert.Equal(2129.03m, result.Total);
    }

    [Fact]
    [Trait("TestId", "ENG-21")]
    public void Calculate_ComponentThrows_MessageStartsWithExceptionTypeName()
    {
        var engine = Create(FakeComponent.Throwing("Boom", Layers.Base, "kaboom"));

        var result = engine.Calculate(January, Snapshot());

        var error = Assert.Single(result.Errors, e => e.Code == ErrorCode.ComponentException);
        Assert.StartsWith("InvalidOperationException:", error.Message);
        Assert.Contains("kaboom", error.Message);
    }

    [Fact]
    [Trait("TestId", "ENG-22")]
    public void Calculate_ComponentReturnsNull_BecomesComponentExceptionFailure()
    {
        var dependent = FakeComponent.Fixed("Dependent", Layers.Offsets, 5m, dependsOn: ["NullMaker"]);
        var engine = Create(
            new FakeComponent("NullMaker", Layers.Base, _ => null!),
            dependent);

        var result = engine.Calculate(January, Snapshot());

        Assert.Equal(CalculationStatus.Partial, result.Status);
        Assert.Equal(ComponentStatus.Failed, Line(result, "NullMaker").Status);
        Assert.Equal(ComponentStatus.Skipped, Line(result, "Dependent").Status);
        Assert.Equal(0, dependent.CallCount);
        var error = Assert.Single(result.Errors, e => e.Code == ErrorCode.ComponentException);
        Assert.Equal("NullMaker", error.ComponentCode);
        Assert.Equal("2025-01", error.Month);
        Assert.Equal(ErrorCategory.Calculation, error.Category);
    }

    // ---------------------------------------------------------------- planned

    [Fact(Skip = "TODO: P2 - null request / null snapshot throw ArgumentNullException")]
    [Trait("TestId", "ENG-19")]
    public void Calculate_NullArguments_ThrowArgumentNullException() { }
}
