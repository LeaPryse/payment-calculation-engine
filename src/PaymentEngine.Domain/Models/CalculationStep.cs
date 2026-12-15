namespace PaymentEngine.Domain;

public sealed record CalculationStep(
    string ComponentCode,
    string Month,
    string Formula,
    IReadOnlyDictionary<string, string> Inputs,
    IReadOnlyList<SourceReference> Sources,
    decimal RawAmount,
    decimal RoundedAmount);
