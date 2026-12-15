namespace PaymentEngine.Tests;

public sealed class MaintenanceComponentTests
{
    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: fixed amount by FacilityType")]
    [Trait("TestId", "MNT-01")]
    public void Calculate_FullMonth_ReturnsPriceAmount() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented: full amount for any covered day")]
    [Trait("TestId", "MNT-02")]
    public void Calculate_PartialMonth_IsNotProrated() { }

    [Fact(Skip = "TODO: P1 - blocked until stub is implemented")]
    [Trait("TestId", "MNT-03")]
    public void Calculate_PriceChangesMidMonth_UsesPriceOnFirstCoveredDay() { }

    [Fact(Skip = "TODO: P0 - blocked until stub is implemented")]
    [Trait("TestId", "MNT-04")]
    public void Calculate_UnknownFacilityType_ReturnsMissingPriceFailure() { }
}
