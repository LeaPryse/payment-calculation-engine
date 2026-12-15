# Payment Calculation Engine

A pure, deterministic .NET 8 library that turns an event (a period plus a `Data` bag) into monthly payment lines with a full audit trace. No DB, no Web API, no UI, and no NuGet packages in `src/`.

Source of truth for names and signatures: `docs/contracts.md`. Rationale: `docs/DESIGN.md`. Test plan and edge-case catalog: `docs/test-plan.md`.
Part A deliverable (Hebrew): `docs/DESIGN.he.pdf`, rendered from `docs/DESIGN.he.md`. `docs/DESIGN.md` is the English version.

## Structure

```
PaymentEngine.sln
Directory.Build.props              net8.0, Nullable, ImplicitUsings, TreatWarningsAsErrors
samples/event.json                 example input
src/
  PaymentEngine.Domain/            records, Result<T>, errors, MoneyRounding (references nothing)
  PaymentEngine.Abstractions/      IPaymentComponent, ICalculationContext, reference-data interfaces
  PaymentEngine.Engine/            parser, validator, MonthSplitter, ComponentRegistry, CalculationEngine,
                                   InMemoryReferenceDataSnapshot (does NOT reference Components)
  PaymentEngine.Components/        BaseCare (implemented), Maintenance, MunicipalityOffset,
                                   ThirdPartyCap, Vat (stubs), DefaultComponents
tests/
  PaymentEngine.Tests/             xUnit; the composition root (registry + snapshot are built in tests)
```

Reference rules: Domain -> nothing; Abstractions -> Domain; Engine and Components -> Abstractions + Domain; Tests -> all.

## Build and test

```bash
dotnet build PaymentEngine.sln -warnaserror
dotnet test PaymentEngine.sln
```

## Usage

```csharp
var registry = ComponentRegistry.Create(DefaultComponents.Create());   // validates and orders components
var snapshot = InMemoryReferenceDataSnapshot.Create("S1", "v1", "ILS", prices, rules);
var engine   = new CalculationEngine(registry.Value);
CalculationResult result = engine.Calculate(File.ReadAllText("samples/event.json"), snapshot.Value);
```

`result.Status` is `Completed`, `Partial` or `Rejected`. A `Partial` result must not be paid as final. See section 4 of `docs/contracts.md` for the error policy.

## Current state

- Engine control flow is complete: parsing and validation, month slicing, registry (duplicates, unknown or forward dependencies, cycles), per-month execution, exception capture, dependent skipping, trace and totals.
- `BaseCare` is fully implemented (effective-dated lookup, proration by days, mid-month price split, trace). Its trace inputs are `SupportLevel`, `CoveredDays`, `DaysInMonth`, `Rate[i]` and `Days[i]` (0-based segment index).
- The other four components are stubs with correct metadata. Their `Calculate` throws `NotImplementedException("TODO: ...")`, which the engine turns into a `ComponentException` error. Running the sample therefore yields `Partial`, with `BaseCare` succeeded and the rest failed or skipped.

## Adding a component

1. Create `sealed class XxxComponent : IPaymentComponent` in `src/PaymentEngine.Components/<Area>/`.
2. Add a unique code to `ComponentCodes` and pick a `Layer` (add a `Layers` constant if needed).
3. Declare every component whose amount you read in `DependsOn` (same or earlier layer, no cycles). Aggregates over earlier layers use `ICalculationContext.PriorResults` instead.
4. Declare `RequiredDataKeys` (add keys to `DataKeys`) and `IsVatable`.
5. Add new price list or rule codes to `PriceListCodes` or `RuleCodes`. Always look up by date; never hard-code rates.
6. Return the raw (unrounded) amount with formula, inputs and sources. Do not round and do not throw; return `Failure` for business errors.
7. Add one line to `DefaultComponents.Create()`.
8. Add tests (happy path, missing price or rule, failed dependency is skipped, trace recalculation).

The engine, registry, splitter and parser are not touched. If `ComponentRegistry.Create` fails, the dependency declaration is wrong.
