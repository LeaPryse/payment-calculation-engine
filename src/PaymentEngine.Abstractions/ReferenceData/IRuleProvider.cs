using PaymentEngine.Domain;

namespace PaymentEngine.Abstractions;

public interface IRuleProvider
{
    /// <summary>The single rule value valid on <paramref name="date"/>, or Failure(MissingRule).</summary>
    Result<RuleValue> Find(string ruleCode, string key, DateOnly date);
}
