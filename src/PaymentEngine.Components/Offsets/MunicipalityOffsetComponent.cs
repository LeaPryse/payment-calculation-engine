using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Components.Offsets;

public sealed class MunicipalityOffsetComponent : IPaymentComponent
{
    public string Code => ComponentCodes.MunicipalityOffset;

    public int Layer => Layers.Offsets;

    public IReadOnlyList<string> DependsOn { get; } = [ComponentCodes.BaseCare];

    public bool IsVatable => true;

    public IReadOnlyList<string> RequiredDataKeys { get; } = [];

    public Result<ComponentAmount> Calculate(ICalculationContext context)
    {
        // TODO: if Data has no MunicipalityCode, return raw 0 with formula "not applicable: no MunicipalityCode" (a traced line).
        // Otherwise pct = Rules.Find(MunicipalityOffsetPct, MunicipalityCode, Month.From).Value and raw = -(GetAmount(BaseCare) * pct).
        throw new NotImplementedException("TODO: MunicipalityOffset = -(BaseCare * municipality pct).");
    }
}
