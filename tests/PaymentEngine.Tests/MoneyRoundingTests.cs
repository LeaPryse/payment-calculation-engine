using PaymentEngine.Domain;

namespace PaymentEngine.Tests;

public sealed class MoneyRoundingTests
{
    [Theory]
    [Trait("TestId", "RND-01")]
    [InlineData("0.125", "0.13")]
    [InlineData("2.675", "2.68")]
    [InlineData("1.005", "1.01")]
    public void Round_MidpointPositive_RoundsAwayFromZero(string raw, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            MoneyRounding.Round(decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    [Trait("TestId", "RND-02")]
    public void Round_MidpointNegative_RoundsAwayFromZero()
    {
        Assert.Equal(-0.13m, MoneyRounding.Round(-0.125m));
        Assert.Equal(-2.68m, MoneyRounding.Round(-2.675m));
    }

    [Fact]
    [Trait("TestId", "RND-03")]
    public void Round_BelowAndAboveMidpoint_RoundsToNearest()
    {
        Assert.Equal(0.12m, MoneyRounding.Round(0.124m));
        Assert.Equal(0.13m, MoneyRounding.Round(0.1251m));
        Assert.Equal(3067.74m, MoneyRounding.Round(3067.7419354838709677m));
    }
}
