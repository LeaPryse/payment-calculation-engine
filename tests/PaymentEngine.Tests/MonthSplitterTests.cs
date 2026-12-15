using PaymentEngine.Domain;
using PaymentEngine.Engine;
using PaymentEngine.Tests.Support;

namespace PaymentEngine.Tests;

public sealed class MonthSplitterTests
{
    [Fact]
    [Trait("TestId", "SPL-01")]
    public void Split_SingleDay_ReturnsOneOneDaySlice()
    {
        var slices = MonthSplitter.Split(Day.Of(2025, 3, 15), Day.Of(2025, 3, 15));

        var slice = Assert.Single(slices);
        Assert.Equal(1, slice.CoveredDays);
        Assert.False(slice.IsFullMonth);
        Assert.Equal("2025-03", slice.Key);
    }

    [Fact]
    [Trait("TestId", "SPL-02")]
    public void Split_FullSingleMonth_ReturnsOneFullMonthSlice()
    {
        var slices = MonthSplitter.Split(Day.Of(2025, 1, 1), Day.Of(2025, 1, 31));

        var slice = Assert.Single(slices);
        Assert.True(slice.IsFullMonth);
        Assert.Equal(31, slice.CoveredDays);
        Assert.Equal(31, slice.DaysInMonth);
    }

    [Fact]
    [Trait("TestId", "SPL-03")]
    public void Split_PeriodInsideOneMonth_ReturnsOnePartialSlice()
    {
        var slices = MonthSplitter.Split(Day.Of(2025, 4, 10), Day.Of(2025, 4, 20));

        var slice = Assert.Single(slices);
        Assert.Equal(new MonthSlice(Day.Of(2025, 4, 10), Day.Of(2025, 4, 20)), slice);
        Assert.Equal(11, slice.CoveredDays);
        Assert.False(slice.IsFullMonth);
    }

    [Fact]
    [Trait("TestId", "SPL-04")]
    public void Split_PartialFirstAndLastMonth_ReturnsThreeSlices()
    {
        var slices = MonthSplitter.Split(Day.Of(2025, 1, 10), Day.Of(2025, 3, 5));

        Assert.Equal(
            [
                new MonthSlice(Day.Of(2025, 1, 10), Day.Of(2025, 1, 31)),
                new MonthSlice(Day.Of(2025, 2, 1), Day.Of(2025, 2, 28)),
                new MonthSlice(Day.Of(2025, 3, 1), Day.Of(2025, 3, 5))
            ],
            slices);
        Assert.Equal([22, 28, 5], slices.Select(s => s.CoveredDays));
        Assert.True(slices[1].IsFullMonth);
    }

    [Fact]
    [Trait("TestId", "SPL-05")]
    public void Split_LeapYearFebruary_Has29Days()
    {
        var slices = MonthSplitter.Split(Day.Of(2024, 2, 1), Day.Of(2024, 2, 29));

        var slice = Assert.Single(slices);
        Assert.Equal(29, slice.DaysInMonth);
        Assert.True(slice.IsFullMonth);
    }

    [Fact]
    [Trait("TestId", "SPL-06")]
    public void Split_NonLeapYearFebruary_Has28Days()
    {
        var slices = MonthSplitter.Split(Day.Of(2025, 2, 1), Day.Of(2025, 2, 28));

        var slice = Assert.Single(slices);
        Assert.Equal(28, slice.DaysInMonth);
        Assert.True(slice.IsFullMonth);
    }

    [Fact]
    [Trait("TestId", "SPL-07")]
    public void Split_YearBoundary_ReturnsSlicesInBothYears()
    {
        var slices = MonthSplitter.Split(Day.Of(2024, 12, 20), Day.Of(2025, 1, 10));

        Assert.Equal(["2024-12", "2025-01"], slices.Select(s => s.Key));
        Assert.Equal(12, slices[0].CoveredDays);
        Assert.Equal(10, slices[1].CoveredDays);
        Assert.Equal(Day.Of(2024, 12, 31), slices[0].To);
        Assert.Equal(Day.Of(2025, 1, 1), slices[1].From);
    }

    [Fact]
    [Trait("TestId", "SPL-08")]
    public void Split_30And31DayMonths_UsesActualMonthLengths()
    {
        var slices = MonthSplitter.Split(Day.Of(2025, 1, 31), Day.Of(2025, 4, 1));

        Assert.Equal([31, 28, 31, 30], slices.Select(s => s.DaysInMonth));
        Assert.Equal([1, 28, 31, 1], slices.Select(s => s.CoveredDays));
    }

    [Fact]
    [Trait("TestId", "SPL-09")]
    public void Split_StartAfterEnd_ThrowsArgumentException()
    {
        // Precondition from the contract: the validator rejects the event first (see VAL-01).
        Assert.Throws<ArgumentException>(() => MonthSplitter.Split(Day.Of(2025, 2, 1), Day.Of(2025, 1, 31)));
    }

    [Theory]
    [Trait("TestId", "SPL-10")]
    [InlineData("2025-01-01", "2025-12-31")]
    [InlineData("2024-02-29", "2024-03-01")]
    [InlineData("2023-12-31", "2024-01-01")]
    [InlineData("2025-05-17", "2025-05-17")]
    public void Split_VariousPeriods_SlicesAreContiguousAndCoverEveryDay(string start, string end)
    {
        var from = DateOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture);
        var to = DateOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture);

        var slices = MonthSplitter.Split(from, to);

        Assert.Equal(from, slices[0].From);
        Assert.Equal(to, slices[^1].To);
        Assert.Equal(to.DayNumber - from.DayNumber + 1, slices.Sum(s => s.CoveredDays));
        for (var i = 0; i < slices.Count - 1; i++)
        {
            Assert.Equal(slices[i].To.AddDays(1), slices[i + 1].From);
        }

        Assert.All(slices, s => Assert.Equal((s.From.Year, s.From.Month), (s.To.Year, s.To.Month)));
    }

    [Fact]
    [Trait("TestId", "SPL-11")]
    public void Split_EndAtDateOnlyMaxValue_Terminates()
    {
        var slices = MonthSplitter.Split(Day.Of(9999, 12, 30), DateOnly.MaxValue);

        var slice = Assert.Single(slices);
        Assert.Equal(2, slice.CoveredDays);
    }
}
