using PaymentEngine.Abstractions;
using PaymentEngine.Domain;
using PaymentEngine.Engine;
using PaymentEngine.Tests.Support;

namespace PaymentEngine.Tests;

public sealed class InMemoryReferenceDataSnapshotTests
{
    private const string Code = "BaseCareRates";
    private const string Key = "L3";

    private static PriceEntry Price(DateOnly from, DateOnly? to, decimal amount = 100m, string key = Key) =>
        new(Code, key, amount, from, to, "PL-1", "v1");

    private static Result<InMemoryReferenceDataSnapshot> Create(params PriceEntry[] prices) =>
        InMemoryReferenceDataSnapshot.Create("snap-1", "2025.1", "ILS", prices, []);

    [Fact]
    [Trait("TestId", "SNP-01")]
    public void Create_OverlappingValidity_ReturnsOverlappingValidity()
    {
        var result = Create(
            Price(Day.Of(2025, 1, 1), Day.Of(2025, 1, 31)),
            Price(Day.Of(2025, 1, 31), Day.Of(2025, 12, 31), 200m));

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.OverlappingValidity && e.Category == ErrorCategory.Configuration);
    }

    [Fact]
    [Trait("TestId", "SNP-12")]
    public void Create_AdjacentRangesWithoutOverlap_Succeeds()
    {
        var result = Create(
            Price(Day.Of(2025, 1, 1), Day.Of(2025, 1, 30)),
            Price(Day.Of(2025, 1, 31), null, 200m));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    [Trait("TestId", "SNP-02")]
    public void Find_ValidFromAndValidToBoundaries_AreInclusive()
    {
        var snapshot = Create(Price(Day.Of(2025, 1, 10), Day.Of(2025, 1, 20))).Value;
        var prices = snapshot.PriceLists;

        Assert.True(prices.Find(Code, Key, Day.Of(2025, 1, 10)).IsSuccess);
        Assert.True(prices.Find(Code, Key, Day.Of(2025, 1, 20)).IsSuccess);
        Assert.True(prices.Find(Code, Key, Day.Of(2025, 1, 9)).IsFailure);
        Assert.True(prices.Find(Code, Key, Day.Of(2025, 1, 21)).IsFailure);
    }

    [Fact]
    [Trait("TestId", "SNP-04")]
    public void Create_ValidToBeforeValidFrom_ReturnsInvalidReferenceData()
    {
        var result = Create(Price(Day.Of(2025, 2, 1), Day.Of(2025, 1, 31)));

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.InvalidReferenceData && e.Category == ErrorCategory.Configuration);
    }

    [Fact]
    [Trait("TestId", "SNP-05")]
    public void Find_NoEntryForDate_ReturnsMissingPriceNotException()
    {
        var prices = Create(Price(Day.Of(2025, 1, 1), Day.Of(2025, 1, 31))).Value.PriceLists;

        var unknownKey = prices.Find(Code, "L9", Day.Of(2025, 1, 15));
        var unknownList = prices.Find("NoSuchList", Key, Day.Of(2025, 1, 15));
        var outsideRange = prices.Find(Code, Key, Day.Of(2024, 12, 31));

        foreach (var result in new[] { unknownKey, unknownList, outsideRange })
        {
            Assert.True(result.IsFailure);
            Assert.Contains(result.Errors, e => e.Code == ErrorCode.MissingPrice);
        }
    }

    [Fact]
    [Trait("TestId", "SNP-06")]
    public void FindCovering_GapBetweenEntries_ReturnsMissingPrice()
    {
        var prices = Create(
            Price(Day.Of(2025, 1, 1), Day.Of(2025, 1, 10)),
            Price(Day.Of(2025, 1, 12), null, 200m)).Value.PriceLists;

        var gapInside = prices.FindCovering(Code, Key, Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));
        var gapAtStart = prices.FindCovering(Code, Key, Day.Of(2024, 12, 31), Day.Of(2025, 1, 10));

        Assert.True(gapInside.IsFailure);
        Assert.Contains(gapInside.Errors, e => e.Code == ErrorCode.MissingPrice);
        Assert.True(gapAtStart.IsFailure);
        Assert.Contains(gapAtStart.Errors, e => e.Code == ErrorCode.MissingPrice);
    }

    [Fact(Skip = "TODO: P1 - null ValidTo is open-ended")]
    [Trait("TestId", "SNP-03")]
    public void Find_OpenEndedValidTo_CoversFutureDates() { }

    [Fact(Skip = "TODO: P1 - mid-month change returns two segments")]
    [Trait("TestId", "SNP-07")]
    public void FindCovering_AdjacentEntries_ReturnsBothOrderedByValidFrom() { }

    [Fact(Skip = "TODO: P2 - empty id, version or currency")]
    [Trait("TestId", "SNP-08")]
    public void Create_BlankSnapshotHeader_ReturnsInvalidReferenceData() { }

    [Fact(Skip = "TODO: P1 - open-ended entry overlaps any later one")]
    [Trait("TestId", "SNP-09")]
    public void Create_OpenEndedEntryFollowedByLaterEntry_ReturnsOverlap() { }

    [Fact(Skip = "TODO: P1 - rules provider mirrors price provider")]
    [Trait("TestId", "SNP-10")]
    public void RuleFind_NoRuleForDate_ReturnsMissingRule() { }

    [Fact(Skip = "TODO: P2 - blank price list code or key")]
    [Trait("TestId", "SNP-11")]
    public void Create_EmptyCodeOrKey_ReturnsInvalidReferenceData() { }
}
