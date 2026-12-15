using PaymentEngine.Abstractions;
using PaymentEngine.Domain;

namespace PaymentEngine.Components.Base;

public sealed class MaintenanceComponent : IPaymentComponent
{
    public string Code => ComponentCodes.Maintenance;

    public int Layer => Layers.Base;

    public IReadOnlyList<string> DependsOn { get; } = [];

    public bool IsVatable => true;

    public IReadOnlyList<string> RequiredDataKeys { get; } = [DataKeys.FacilityType];

    public Result<ComponentAmount> Calculate(ICalculationContext context)
    {
        // TODO: raw = PriceLists.Find(MaintenanceRates, Data[FacilityType], Month.From).Amount.
        // Fixed monthly amount, not prorated. Trace the price entry via ToSource(). A missing price returns Failure(MissingPrice).
        throw new NotImplementedException("TODO: Maintenance = fixed price by FacilityType valid on Month.From, no proration.");
    }
}
