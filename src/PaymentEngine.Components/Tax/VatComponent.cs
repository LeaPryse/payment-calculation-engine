using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Components.Tax;

public sealed class VatComponent : IPaymentComponent
{
    public string Code => ComponentCodes.Vat;

    public int Layer => Layers.Tax;

    public IReadOnlyList<string> DependsOn { get; } = [];

    public bool IsVatable => false;

    public IReadOnlyList<string> RequiredDataKeys { get; } = [];

    public Result<ComponentAmount> Calculate(ICalculationContext context)
    {
        // TODO: if any PriorResults entry has IsVatable and Status != Succeeded, return Failure(UpstreamIncomplete): never compute VAT on a partial base.
        // Otherwise rate = Rules.Find(VatRate, RuleKeys.Global, Month.From).Value, base = sum of Amount of vatable Succeeded PriorResults,
        // raw = rate * base. List each base line in the trace Inputs.
        throw new NotImplementedException("TODO: Vat = VatRate * sum of vatable rounded lines from earlier layers.");
    }
}
