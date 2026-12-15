namespace PaymentEngine.Tests;

public sealed class VatComponentTests
{
    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: 18% x 920.00 = 165.60")]
    [Trait("TestId", "VAT-01")]
    public void Calculate_VatableLines_Returns18PercentOfRoundedSum() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented")]
    [Trait("TestId", "VAT-02")]
    public void Calculate_NothingVatable_ReturnsZero() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: never compute VAT on a partial base")]
    [Trait("TestId", "VAT-03")]
    public void Calculate_VatableLineNotSucceeded_ReturnsUpstreamIncomplete() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented: effective-dated VatRate")]
    [Trait("TestId", "VAT-04")]
    public void Calculate_RateChangesMidPeriod_UsesRateValidOnMonthStart() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented")]
    [Trait("TestId", "VAT-05")]
    public void Calculate_MissingVatRule_ReturnsMissingRuleFailure() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: VAT base is the sum of rounded lines")]
    [Trait("TestId", "VAT-06")]
    public void Calculate_PriorLines_UsesRoundedAmountsNotRaw() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented")]
    [Trait("TestId", "VAT-07")]
    public void Calculate_NonVatableLines_AreExcludedFromBase() { }
}
