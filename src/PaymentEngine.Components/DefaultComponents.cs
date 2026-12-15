using PaymentEngine.Abstractions;
using PaymentEngine.Components.Base;
using PaymentEngine.Components.Offsets;
using PaymentEngine.Components.Tax;

namespace PaymentEngine.Components;

/// <summary>The registration list. This is the only place to edit when adding a component.</summary>
public static class DefaultComponents
{
    public static IReadOnlyList<IPaymentComponent> Create() =>
    [
        new BaseCareComponent(),
        new MaintenanceComponent(),
        new MunicipalityOffsetComponent(),
        new ThirdPartyCapComponent(),
        new VatComponent()
    ];
}
