namespace PaymentEngine.Tests;

public sealed class MunicipalityOffsetComponentTests
{
    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: 1000 x 20% = -200")]
    [Trait("TestId", "MUN-01")]
    public void Calculate_TwentyPercent_ReturnsNegativeShareOfBaseCare() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: not applicable line, formula says so")]
    [Trait("TestId", "MUN-02")]
    public void Calculate_NoMunicipalityCode_ReturnsZeroTracedLine() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented")]
    [Trait("TestId", "MUN-03")]
    public void Calculate_ZeroPercent_ReturnsZero() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented")]
    [Trait("TestId", "MUN-04")]
    public void Calculate_HundredPercent_ReturnsMinusBaseCare() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented")]
    [Trait("TestId", "MUN-05")]
    public void Calculate_UnknownMunicipalityCode_ReturnsMissingRuleFailure() { }
}
