using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Components.Offsets;

public sealed class ThirdPartyCapComponent : IPaymentComponent
{
    public string Code => ComponentCodes.ThirdPartyCap;

    public int Layer => Layers.Offsets;

    public IReadOnlyList<string> DependsOn { get; } = [ComponentCodes.BaseCare, ComponentCodes.MunicipalityOffset];

    public bool IsVatable => true;

    public IReadOnlyList<string> RequiredDataKeys { get; } = [];

    public Result<ComponentAmount> Calculate(ICalculationContext context)
    {
        // TODO: if Data has no ThirdPartyCode, return raw 0 (traced). Otherwise pct = Rules.Find(ThirdPartyPct, ThirdPartyCode, Month.From).Value
        // and raw = -(pct * (GetAmount(BaseCare) + GetAmount(MunicipalityOffset))). The offset is negative, so this is the remainder after the offset.
        throw new NotImplementedException("TODO: ThirdPartyCap = -(third party pct * (BaseCare + MunicipalityOffset)).");
    }
}
