using PaymentEngine.Abstractions;
using PaymentEngine.Components;
using PaymentEngine.Domain;
using PaymentEngine.Engine;
using PaymentEngine.Tests.Support;

namespace PaymentEngine.Tests;

public sealed class ComponentRegistryTests
{
    private static FakeComponent F(string code, int layer, params string[] dependsOn) =>
        FakeComponent.Fixed(code, layer, 1m, dependsOn);

    [Fact]
    [Trait("TestId", "REG-01")]
    public void Create_DuplicateCode_ReturnsDuplicateComponent()
    {
        var result = ComponentRegistry.Create([F("A", 1), F("A", 2)]);

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.DuplicateComponent && e.Category == ErrorCategory.Configuration);
    }

    [Fact]
    [Trait("TestId", "REG-02")]
    public void Create_UnknownDependency_ReturnsUnknownDependency()
    {
        var result = ComponentRegistry.Create([F("A", 1, "Ghost")]);

        Assert.Contains(result.Errors, e => e.Code == ErrorCode.UnknownDependency);
    }

    [Fact]
    [Trait("TestId", "REG-03")]
    public void Create_DependencyInLaterLayer_ReturnsDependencyInLaterLayer()
    {
        var result = ComponentRegistry.Create([F("A", 1, "B"), F("B", 2)]);

        Assert.Contains(result.Errors, e => e.Code == ErrorCode.DependencyInLaterLayer);
    }

    [Fact]
    [Trait("TestId", "REG-04")]
    public void Create_SameLayerCycle_ReturnsDependencyCycle()
    {
        var result = ComponentRegistry.Create([F("A", 2, "B"), F("B", 2, "A")]);

        Assert.Contains(result.Errors, e => e.Code == ErrorCode.DependencyCycle);
    }

    [Fact]
    [Trait("TestId", "REG-05")]
    public void Create_ShuffledInput_ProducesSameExecutionPlan()
    {
        IPaymentComponent[] Build() =>
        [
            F("Zeta", 1), F("Alpha", 1), F("Cap", 2, "Offset"), F("Offset", 2, "Alpha"), F("Tax", 3)
        ];

        var forward = ComponentRegistry.Create(Build()).Value.ExecutionPlan.Select(c => c.Code);
        var reversed = ComponentRegistry.Create(Build().Reverse()).Value.ExecutionPlan.Select(c => c.Code);

        Assert.Equal(["Alpha", "Zeta", "Offset", "Cap", "Tax"], forward);
        Assert.Equal(forward, reversed);
    }

    [Fact]
    [Trait("TestId", "REG-06")]
    public void Create_LayerBelowOne_ReturnsInvalidLayer()
    {
        var result = ComponentRegistry.Create([F("A", 0)]);

        Assert.Contains(result.Errors, e => e.Code == ErrorCode.InvalidLayer);
    }

    [Fact]
    [Trait("TestId", "REG-07")]
    public void Create_DefaultComponentsPlusExtraComponent_PlansAllWithoutEngineChange()
    {
        var extra = F("Bonus", Layers.Offsets, ComponentCodes.BaseCare);

        var registry = ComponentRegistry.Create(DefaultComponents.Create().Append(extra)).Value;

        Assert.Equal(
            [
                ComponentCodes.BaseCare, ComponentCodes.Maintenance,
                "Bonus", ComponentCodes.MunicipalityOffset, ComponentCodes.ThirdPartyCap,
                ComponentCodes.Vat
            ],
            registry.ExecutionPlan.Select(c => c.Code));
    }

    [Fact]
    [Trait("TestId", "REG-08")]
    public void Create_DefaultComponents_ValidWithDocumentedOrderAndRequiredKeys()
    {
        var result = ComponentRegistry.Create(DefaultComponents.Create());

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [
                ComponentCodes.BaseCare, ComponentCodes.Maintenance,
                ComponentCodes.MunicipalityOffset, ComponentCodes.ThirdPartyCap,
                ComponentCodes.Vat
            ],
            result.Value.ExecutionPlan.Select(c => c.Code));
        Assert.Equal([DataKeys.FacilityType, DataKeys.SupportLevel], result.Value.RequiredDataKeys);
    }

    [Fact]
    [Trait("TestId", "REG-09")]
    public void Create_NullElementInComponentList_ThrowsArgumentException()
    {
        var components = new List<IPaymentComponent> { F("A", 1), null! };

        var ex = Assert.Throws<ArgumentException>(() => ComponentRegistry.Create(components));

        Assert.Equal("components", ex.ParamName);
    }

    [Fact]
    [Trait("TestId", "ARC-01")]
    public void EngineAssembly_DoesNotReferenceComponentsAssembly()
    {
        var referenced = typeof(CalculationEngine).Assembly.GetReferencedAssemblies().Select(a => a.Name);

        Assert.DoesNotContain("PaymentEngine.Components", referenced);
    }
}
