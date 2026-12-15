namespace PaymentEngine.Abstractions;

/// <summary>Well-known layer numbers. Layer is an int so new layers can be added without changing the engine.</summary>
public static class Layers
{
    public const int Base = 1;
    public const int Offsets = 2;
    public const int Tax = 3;
}
