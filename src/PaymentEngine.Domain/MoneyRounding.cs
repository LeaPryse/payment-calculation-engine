namespace PaymentEngine.Domain;

public static class MoneyRounding
{
    public const int Decimals = 2;
    public const MidpointRounding Mode = MidpointRounding.AwayFromZero;

    public static decimal Round(decimal amount) => Math.Round(amount, Decimals, Mode);
}
