using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

internal sealed class InMemoryRuleProvider : IRuleProvider
{
    private readonly EffectiveDatedIndex<RuleValue> _index;

    public InMemoryRuleProvider(EffectiveDatedIndex<RuleValue> index)
    {
        _index = index;
    }

    public Result<RuleValue> Find(string ruleCode, string key, DateOnly date) =>
        _index.Find(ruleCode, key, date) is { } rule
            ? Result<RuleValue>.Success(rule)
            : Result<RuleValue>.Failure(CalculationError.Calculation(
                ErrorCode.MissingRule, $"No rule '{ruleCode}' for key '{key}' on {date:yyyy-MM-dd}."));
}
