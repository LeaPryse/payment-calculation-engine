using PaymentEngine.Components;
using PaymentEngine.Domain;
using PaymentEngine.Engine;
using PaymentEngine.Tests.Support;
using static PaymentEngine.Tests.Support.EngineFactory;

namespace PaymentEngine.Tests;

public sealed class EndToEndCalculationTests
{
    // EXPECTED TO CHANGE when the stub components (Maintenance, MunicipalityOffset, ThirdPartyCap, Vat) are
    // implemented: today those lines Fail/Skip and the event is Partial. This test therefore asserts only what is
    // stable (not Rejected, BaseCare Succeeded with a trace) and deliberately NOT Status == Partial or the other
    // lines. Once the stubs exist, replace it with E2E-01 (worked example) and E2E-02.
    [Fact]
    [Trait("TestId", "E2E-06")]
    public void SampleEvent_RunsEndToEnd_ReturnsPartialWithBaseCareSucceeded()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "event.json"));
        var snapshot = new SnapshotBuilder()
            .WithBaseCareRate("L3", 3000m, Day.Of(2025, 1, 1))
            .Build();
        var engine = Create(DefaultComponents.Create());

        var result = engine.Calculate(json, snapshot);

        Assert.NotEqual(CalculationStatus.Rejected, result.Status);
        Assert.Equal("EVT-2025-0001", result.EventId);
        Assert.Equal(["2025-01", "2025-02"], result.Months.Select(m => m.Month.Key));
        for (var i = 0; i < 2; i++)
        {
            var baseCare = Line(result, ComponentCodes.BaseCare, i);
            Assert.Equal(ComponentStatus.Succeeded, baseCare.Status);
            Assert.NotNull(baseCare.Step);
            Assert.False(string.IsNullOrWhiteSpace(baseCare.Step!.Formula));
            Assert.Equal(baseCare.Amount, baseCare.Step.RoundedAmount);
        }

        Assert.Equal(2129.03m, Line(result, ComponentCodes.BaseCare, 0).Amount); // 22 of 31 days
        Assert.Equal(1500.00m, Line(result, ComponentCodes.BaseCare, 1).Amount); // 14 of 28 days
    }

    [Fact(Skip = "TODO: P0 - blocked until stubs are implemented: 1000 + 200 - 200 - 80 + 165.60")]
    [Trait("TestId", "E2E-01")]
    public void Calculate_WorkedExample_TotalIs1085_60() { }

    [Fact(Skip = "TODO: P0 - blocked until stubs are implemented: real components error policy")]
    [Trait("TestId", "E2E-02")]
    public void Calculate_BaseCareMissing_OffsetsSkippedVatFailedMaintenanceSucceeds_Partial() { }

    [Fact(Skip = "TODO: P1 - blocked until stubs are implemented: same-layer dependency cascade")]
    [Trait("TestId", "E2E-03")]
    public void Calculate_MunicipalityOffsetFails_ThirdPartyCapSkipped() { }

    [Fact(Skip = "TODO: P1 - blocked until stubs are implemented: no cumulative rounding drift")]
    [Trait("TestId", "E2E-04")]
    public void Calculate_MultiMonthWithPriceChange_RoundsPerMonthWithoutDrift() { }

    [Fact(Skip = "TODO: P2 - golden JSON events with PO-approved expectations")]
    [Trait("TestId", "E2E-05")]
    public void Calculate_GoldenFileEvents_MatchExpectedResults() { }
}
