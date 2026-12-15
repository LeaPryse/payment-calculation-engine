namespace PaymentEngine.Tests;

public sealed class ThirdPartyCapComponentTests
{
    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: -(10% x (1000 - 200))")]
    [Trait("TestId", "TPC-01")]
    public void Calculate_TenPercentOfRemainder_ReturnsMinus80ForWorkedExample() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented")]
    [Trait("TestId", "TPC-02")]
    public void Calculate_NoThirdPartyCode_ReturnsZeroTracedLine() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented")]
    [Trait("TestId", "TPC-03")]
    public void Calculate_ZeroRemainder_ReturnsZero() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented: offset above 100%")]
    [Trait("TestId", "TPC-04")]
    public void Calculate_NegativeRemainder_IsNotClamped() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented")]
    [Trait("TestId", "TPC-05")]
    public void Calculate_MissingRule_ReturnsMissingRuleFailure() { }
}
