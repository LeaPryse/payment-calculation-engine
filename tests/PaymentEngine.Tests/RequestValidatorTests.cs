using PaymentEngine.Components;
using PaymentEngine.Components.Base;
using PaymentEngine.Domain;
using PaymentEngine.Engine;
using PaymentEngine.Tests.Support;

namespace PaymentEngine.Tests;

public sealed class RequestValidatorTests
{
    private static readonly DateOnly Jan1 = Day.Of(2025, 1, 1);
    private static readonly DateOnly Jan31 = Day.Of(2025, 1, 31);

    [Fact]
    [Trait("TestId", "VAL-01")]
    public void Validate_StartAfterEnd_ReturnsInvalidPeriod()
    {
        var request = Requests.Create(Jan31, Jan1);

        var errors = RequestValidator.Validate(request, [DataKeys.SupportLevel]);

        var error = Assert.Single(errors);
        Assert.Equal(ErrorCode.InvalidPeriod, error.Code);
        Assert.Equal(ErrorCategory.Validation, error.Category);
    }

    [Fact]
    [Trait("TestId", "VAL-08")]
    public void Validate_StartEqualsEnd_ReturnsNoErrors()
    {
        var request = Requests.Create(Jan1, Jan1);

        Assert.Empty(RequestValidator.Validate(request, [DataKeys.SupportLevel]));
    }

    [Fact]
    [Trait("TestId", "VAL-02")]
    public void Validate_MissingSupportLevel_ReturnsMissingDataKey()
    {
        var request = Requests.Create(Jan1, Jan31, data: new Dictionary<string, string> { [DataKeys.FacilityType] = "Residential" });

        var errors = RequestValidator.Validate(request, new BaseCareComponent().RequiredDataKeys.ToArray());

        var error = Assert.Single(errors);
        Assert.Equal(ErrorCode.MissingDataKey, error.Code);
        Assert.Contains(DataKeys.SupportLevel, error.Message);
    }

    [Fact]
    [Trait("TestId", "VAL-03")]
    public void Validate_MissingFacilityType_ReturnsMissingDataKey()
    {
        var request = Requests.Create(Jan1, Jan31);

        var errors = RequestValidator.Validate(request, new MaintenanceComponent().RequiredDataKeys.ToArray());

        var error = Assert.Single(errors);
        Assert.Equal(ErrorCode.MissingDataKey, error.Code);
        Assert.Contains(DataKeys.FacilityType, error.Message);
    }

    [Fact(Skip = "TODO: P1 - blank string counts as missing")]
    [Trait("TestId", "VAL-04")]
    public void Validate_EmptyRequiredValue_ReturnsMissingDataKey() { }

    [Fact(Skip = "TODO: P1 - blank EventId")]
    [Trait("TestId", "VAL-05")]
    public void Validate_EmptyEventId_ReturnsMissingField() { }

    [Fact(Skip = "TODO: P1 - extra keys ignored")]
    [Trait("TestId", "VAL-06")]
    public void Validate_UnknownDataKeys_ReturnsNoErrors() { }

    [Fact(Skip = "TODO: P2 - errors are accumulated, not first-only")]
    [Trait("TestId", "VAL-07")]
    public void Validate_MultipleProblems_ReturnsAllErrors() { }
}
