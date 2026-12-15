using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

/// <summary>
/// What a component returns: the RAW (unrounded) amount and its explanation.
/// The engine rounds it and builds the <see cref="CalculationStep"/>.
/// </summary>
public sealed record ComponentAmount(
    decimal RawAmount,
    string Formula,
    IReadOnlyDictionary<string, string> Inputs,
    IReadOnlyList<SourceReference> Sources);
