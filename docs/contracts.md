# Contracts — Payment Calculation Engine (developer handoff)

> **Change log**
> - v1 (initial): first version. This file is the source of truth for names and signatures. `docs/DESIGN.md` uses the same names. Any change to a contract must update both documents and add a line here.
> - v2 (review fixes, docs only, no signature change): section 1 lists the internal Engine helpers. The section 3 pseudo-code uses the real 6-argument `CalculationContext` constructor. Section 5 rule 7 states the mid-month policy: prices split the slice, rules and the VAT rate use the value on `Month.From` (to be confirmed by the PO). `docs/analysis.md` and `docs/DESIGN.md` are aligned.

Inputs: `docs/assignment.md`, `docs/analysis.md` (assumptions 1–25 apply unless overridden here), `docs/DESIGN.md`.

---

## 1. Solution layout and reference rules

```
PaymentEngine.sln
Directory.Build.props            # net8.0, Nullable, ImplicitUsings, TreatWarningsAsErrors
src/
  PaymentEngine.Domain/          # Models/, Errors/, Result.cs, MoneyRounding.cs
  PaymentEngine.Abstractions/    # IPaymentComponent, ICalculationContext, ComponentAmount, Layers,
                                 # ReferenceData/ (IReferenceDataSnapshot, IPriceListProvider, IRuleProvider,
                                 #                 PriceEntry, RuleValue, RuleKeys)
  PaymentEngine.Engine/          # Parsing/ (EventJsonParser, RequestValidator), MonthSplitter,
                                 # ComponentRegistry, CalculationEngine, CalculationContext (internal),
                                 # ReferenceData/InMemoryReferenceDataSnapshot
                                 # internal helpers: MonthCalculator, ComponentSetValidator, ExecutionPlanner, ReferenceData/EffectiveDatedIndex<T>, ReferenceData/InMemoryPriceListProvider, ReferenceData/InMemoryRuleProvider
  PaymentEngine.Components/      # ComponentCodes, DataKeys, PriceListCodes, RuleCodes, DefaultComponents,
                                 # Base/BaseCareComponent, Base/MaintenanceComponent,
                                 # Offsets/MunicipalityOffsetComponent, Offsets/ThirdPartyCapComponent,
                                 # Tax/VatComponent
tests/
  PaymentEngine.Tests/           # xUnit; composition root (registry + snapshot built in tests)
```

| Project | May reference | Must NOT reference |
|---|---|---|
| `PaymentEngine.Domain` | nothing | everything else |
| `PaymentEngine.Abstractions` | Domain | Engine, Components |
| `PaymentEngine.Engine` | Domain, Abstractions | **Components** (the engine knows no concrete component) |
| `PaymentEngine.Components` | Domain, Abstractions | Engine |
| `PaymentEngine.Tests` | all | — |

Conventions: file-scoped namespaces. Classes are `sealed` by default. Models are `record`s. Money is `decimal`. Dates are `DateOnly`. Parsing and formatting use `CultureInfo.InvariantCulture`. The only JSON library is `System.Text.Json`. Namespaces follow the project name (`PaymentEngine.Domain`, `PaymentEngine.Abstractions`, `PaymentEngine.Engine`, `PaymentEngine.Components`), and component classes are in sub-namespaces `.Base`, `.Offsets`, `.Tax`.

---

## 2. Public contracts (C# signatures)

### 2.1 Domain (`PaymentEngine.Domain`)

```csharp
using System.Diagnostics.CodeAnalysis;

// ---------- Input ----------
public sealed record CalculationRequest(
    string EventId,
    DateOnly StartDate,
    DateOnly EndDate,          // inclusive
    EventData Data);

/// Case-sensitive key/value bag from the event "Data" object.
/// Scalar JSON values are stored as invariant strings. Nested objects/arrays are stored as raw JSON text.
public sealed class EventData
{
    public EventData(IReadOnlyDictionary<string, string> values);
    public static EventData Empty { get; }
    public IReadOnlyDictionary<string, string> Values { get; }
    public bool TryGet(string key, [NotNullWhen(true)] out string? value);
}

// ---------- Month slicing ----------
/// One calendar-month slice of the period. Invariant: From <= To, same year and month (enforced by MonthSplitter).
public sealed record MonthSlice(DateOnly From, DateOnly To)
{
    public int Year => From.Year;
    public int Month => From.Month;
    public int DaysInMonth => DateTime.DaysInMonth(Year, Month);
    public int CoveredDays => To.DayNumber - From.DayNumber + 1;
    public bool IsFullMonth => CoveredDays == DaysInMonth;
    public string Key => $"{Year:D4}-{Month:D2}";   // e.g. "2025-01"
}

// ---------- Trace ----------
public sealed record SourceReference(
    string SourceType,         // "PriceList" | "Rule"
    string SourceId,           // price list code / rule code
    string Key,                // lookup key, e.g. SupportLevel value
    string Version,
    DateOnly ValidFrom,
    DateOnly? ValidTo);        // null = open-ended; inclusive

/// One explainable step: one per component per month.
public sealed record CalculationStep(
    string ComponentCode,
    string Month,                                  // MonthSlice.Key
    string Formula,                                // human-readable, with values substituted
    IReadOnlyDictionary<string, string> Inputs,    // invariant-culture values
    IReadOnlyList<SourceReference> Sources,
    decimal RawAmount,                             // unrounded, as returned by the component
    decimal RoundedAmount);                        // MoneyRounding.Round(RawAmount)

// ---------- Output ----------
public enum ComponentStatus { Succeeded, Failed, Skipped }

public sealed record ComponentResult(
    string ComponentCode,
    int Layer,
    string Month,              // MonthSlice.Key
    ComponentStatus Status,
    bool IsVatable,
    decimal? Amount,           // rounded; non-null only when Status == Succeeded
    CalculationStep? Step);    // non-null only when Status == Succeeded

public sealed record MonthResult(
    MonthSlice Month,
    IReadOnlyList<ComponentResult> Lines,   // in execution-plan order, includes Failed/Skipped lines
    decimal Total,                          // sum of rounded Succeeded lines (incl. Vat)
    bool IsComplete);                       // all lines Succeeded

public enum CalculationStatus { Completed, Partial, Rejected }

public sealed record CalculationResult(
    string? EventId,                        // null only if JSON could not be parsed
    CalculationStatus Status,
    string? SnapshotId,
    string? SnapshotVersion,
    string Currency,                        // from snapshot, e.g. "ILS"
    IReadOnlyList<MonthResult> Months,      // empty when Rejected
    decimal Total,                          // sum of month totals; 0 when Rejected
    bool IsComplete,                        // Status == Completed
    IReadOnlyList<CalculationError> Errors);

// ---------- Errors ----------
public enum ErrorCategory
{
    Validation,      // bad input -> event Rejected
    Configuration,   // bad registry / reference data -> fails at startup or snapshot load
    Calculation      // runtime business failure -> fails the component only
}

public enum ErrorCode
{
    // Validation
    InvalidJson,
    MissingField,            // EventId / StartDate / EndDate / Data missing or null
    InvalidDate,             // not yyyy-MM-dd
    InvalidPeriod,           // StartDate > EndDate
    MissingDataKey,          // a key in some component's RequiredDataKeys is absent or empty

    // Configuration
    InvalidComponent,        // empty Code, null DependsOn/RequiredDataKeys
    DuplicateComponent,
    UnknownDependency,
    DependencyInLaterLayer,
    DependencyCycle,
    InvalidLayer,            // Layer < 1
    OverlappingValidity,     // same (code, key) with overlapping date ranges
    InvalidReferenceData,    // ValidTo < ValidFrom, empty code/key, etc.

    // Calculation
    MissingPrice,
    MissingRule,
    DependencyFailed,        // a declared dependency did not succeed -> Skipped
    UndeclaredDependency,    // GetAmount called for a code not in DependsOn
    UpstreamIncomplete,      // aggregate (e.g. Vat) cannot compute because an input line is missing
    ComponentException       // unexpected exception caught by the engine
}

public sealed record CalculationError(
    ErrorCode Code,
    ErrorCategory Category,
    string Message,
    string? ComponentCode = null,
    string? Month = null)               // MonthSlice.Key
{
    public static CalculationError Validation(ErrorCode code, string message);
    public static CalculationError Configuration(ErrorCode code, string message, string? componentCode = null);
    public static CalculationError Calculation(ErrorCode code, string message,
                                               string? componentCode = null, string? month = null);
}

// ---------- Result type ----------
public sealed class Result<T>
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    /// Throws InvalidOperationException when IsFailure.
    public T Value { get; }
    /// Empty when IsSuccess.
    public IReadOnlyList<CalculationError> Errors { get; }

    public static Result<T> Success(T value);
    public static Result<T> Failure(params CalculationError[] errors);       // at least one error
    public static Result<T> Failure(IEnumerable<CalculationError> errors);
}

// ---------- Rounding ----------
public static class MoneyRounding
{
    public const int Decimals = 2;
    public const MidpointRounding Mode = MidpointRounding.AwayFromZero;
    public static decimal Round(decimal amount) => Math.Round(amount, Decimals, Mode);
}
```

### 2.2 Abstractions (`PaymentEngine.Abstractions`)

```csharp
/// Well-known layer numbers. Layer is an int so new layers can be added without changing the engine.
public static class Layers
{
    public const int Base = 1;
    public const int Offsets = 2;
    public const int Tax = 3;
}

/// What a component returns: the RAW (unrounded) amount and its explanation.
/// The engine rounds it and builds the CalculationStep.
public sealed record ComponentAmount(
    decimal RawAmount,
    string Formula,
    IReadOnlyDictionary<string, string> Inputs,
    IReadOnlyList<SourceReference> Sources);

/// One payment line. Implementations must be stateless, pure and deterministic:
/// no I/O, no clock, no randomness. All data comes from the context.
public interface IPaymentComponent
{
    /// Unique, stable code, e.g. "BaseCare". Used in traces, errors and DependsOn.
    string Code { get; }
    /// Execution layer (>= 1). See Layers.
    int Layer { get; }
    /// Codes this component reads via ICalculationContext.GetAmount. Each code must be in the same
    /// or an earlier layer, and there must be no cycles. Validated by ComponentRegistry.Create.
    IReadOnlyList<string> DependsOn { get; }
    /// Whether this line is part of the VAT base.
    bool IsVatable { get; }
    /// Data keys that must be present in the event. Checked before calculation; missing -> event Rejected.
    IReadOnlyList<string> RequiredDataKeys { get; }
    /// Calculates the raw amount for ctx.Month. Return Failure for business errors; do not throw.
    Result<ComponentAmount> Calculate(ICalculationContext context);
}

/// Read-only view given to a component for one month.
public interface ICalculationContext
{
    CalculationRequest Request { get; }
    MonthSlice Month { get; }
    IReferenceDataSnapshot ReferenceData { get; }

    /// Rounded amount of a declared dependency for this month.
    /// Failure(UndeclaredDependency) if code is not in the current component's DependsOn.
    /// Failure(DependencyFailed) if the dependency did not succeed (normally unreachable: the engine skips first).
    Result<decimal> GetAmount(string componentCode);

    /// All results (Succeeded/Failed/Skipped) of components in EARLIER layers for this month,
    /// in execution order. Intended for aggregate components such as Vat.
    IReadOnlyList<ComponentResult> PriorResults { get; }
}
```

**Reference data** (`PaymentEngine.Abstractions`, folder `ReferenceData/`):

```csharp
public sealed record PriceEntry(
    string PriceListCode, string Key, decimal Amount,
    DateOnly ValidFrom, DateOnly? ValidTo,          // inclusive; null ValidTo = open-ended
    string SourceId, string Version)
{
    public bool Covers(DateOnly date);
    public SourceReference ToSource();               // SourceType = "PriceList"
}

public sealed record RuleValue(
    string RuleCode, string Key, decimal Value,       // percentages as fractions: 0.20 = 20%
    DateOnly ValidFrom, DateOnly? ValidTo,
    string SourceId, string Version)
{
    public bool Covers(DateOnly date);
    public SourceReference ToSource();               // SourceType = "Rule"
}

public static class RuleKeys
{
    /// Key for rules that are not keyed by event data (e.g. VatRate).
    public const string Global = "*";
}

public interface IPriceListProvider
{
    /// The single entry valid on `date`, or Failure(MissingPrice).
    Result<PriceEntry> Find(string priceListCode, string key, DateOnly date);

    /// Entries that together cover every day of [from, to], ordered by ValidFrom.
    /// Failure(MissingPrice) if any day is uncovered. Used for mid-month price changes.
    Result<IReadOnlyList<PriceEntry>> FindCovering(string priceListCode, string key, DateOnly from, DateOnly to);
}

public interface IRuleProvider
{
    /// The single rule value valid on `date`, or Failure(MissingRule).
    Result<RuleValue> Find(string ruleCode, string key, DateOnly date);
}

/// Immutable, pre-loaded reference data. No I/O after construction.
public interface IReferenceDataSnapshot
{
    string SnapshotId { get; }
    string Version { get; }
    string Currency { get; }          // single currency, e.g. "ILS"
    IPriceListProvider PriceLists { get; }
    IRuleProvider Rules { get; }
}
```

### 2.3 Engine (`PaymentEngine.Engine`)

```csharp
public static class EventJsonParser
{
    /// Parses {EventId, StartDate, EndDate, Data}. Property names are case-sensitive. Dates must be "yyyy-MM-dd".
    /// Failure: InvalidJson | MissingField | InvalidDate.
    public static Result<CalculationRequest> Parse(string json);
}

public static class RequestValidator
{
    /// InvalidPeriod (StartDate > EndDate), MissingField (empty EventId), MissingDataKey.
    public static IReadOnlyList<CalculationError> Validate(
        CalculationRequest request, IReadOnlyCollection<string> requiredDataKeys);
}

public static class MonthSplitter
{
    /// Calendar-month slices of [start, end] (inclusive). Precondition: start <= end.
    public static IReadOnlyList<MonthSlice> Split(DateOnly start, DateOnly end);
}

public sealed class ComponentRegistry
{
    /// Validates and orders components. Failure carries Configuration errors.
    public static Result<ComponentRegistry> Create(IEnumerable<IPaymentComponent> components);
    /// Deterministic execution order: Layer asc, then topological order of same-layer DependsOn, ties by Code (ordinal).
    public IReadOnlyList<IPaymentComponent> ExecutionPlan { get; }
    /// Union of all components' RequiredDataKeys.
    public IReadOnlyCollection<string> RequiredDataKeys { get; }
}

public sealed class CalculationEngine
{
    public CalculationEngine(ComponentRegistry registry);
    public CalculationResult Calculate(string eventJson, IReferenceDataSnapshot snapshot);
    public CalculationResult Calculate(CalculationRequest request, IReferenceDataSnapshot snapshot);
}

public sealed class InMemoryReferenceDataSnapshot : IReferenceDataSnapshot
{
    /// Validates the data: OverlappingValidity, InvalidReferenceData. Copies the input into immutable collections.
    public static Result<InMemoryReferenceDataSnapshot> Create(
        string snapshotId, string version, string currency,
        IEnumerable<PriceEntry> prices, IEnumerable<RuleValue> rules);
    // + IReferenceDataSnapshot members
}

// internal sealed class CalculationContext : ICalculationContext   (not public)
```

### 2.4 Components (`PaymentEngine.Components`)

```csharp
public static class ComponentCodes
{
    public const string BaseCare = "BaseCare";
    public const string Maintenance = "Maintenance";
    public const string MunicipalityOffset = "MunicipalityOffset";
    public const string ThirdPartyCap = "ThirdPartyCap";
    public const string Vat = "Vat";
}

public static class DataKeys
{
    public const string SupportLevel = "SupportLevel";         // required by BaseCare
    public const string FacilityType = "FacilityType";         // required by Maintenance
    public const string MunicipalityCode = "MunicipalityCode"; // optional
    public const string ThirdPartyCode = "ThirdPartyCode";     // optional
}

public static class PriceListCodes
{
    public const string BaseCareRates = "BaseCareRates";         // key = SupportLevel
    public const string MaintenanceRates = "MaintenanceRates";   // key = FacilityType
}

public static class RuleCodes
{
    public const string MunicipalityOffsetPct = "MunicipalityOffsetPct"; // key = MunicipalityCode
    public const string ThirdPartyPct = "ThirdPartyPct";                 // key = ThirdPartyCode
    public const string VatRate = "VatRate";                             // key = RuleKeys.Global, seeded 0.18
}

/// The registration list. This is the only place to edit when adding a component.
public static class DefaultComponents
{
    public static IReadOnlyList<IPaymentComponent> Create();
}
```

| Class (namespace) | Code | Layer | DependsOn | IsVatable | RequiredDataKeys | Status in skeleton |
|---|---|---|---|---|---|---|
| `BaseCareComponent` (`.Base`) | BaseCare | 1 | – | true | SupportLevel | **Fully implemented** |
| `MaintenanceComponent` (`.Base`) | Maintenance | 1 | – | true | FacilityType | Stub |
| `MunicipalityOffsetComponent` (`.Offsets`) | MunicipalityOffset | 2 | BaseCare | true | – | Stub |
| `ThirdPartyCapComponent` (`.Offsets`) | ThirdPartyCap | 2 | BaseCare, MunicipalityOffset | true | – | Stub |
| `VatComponent` (`.Tax`) | Vat | 3 | – (reads `PriorResults`) | false | – | Stub |

Stubs implement every property for real, so the registry, ordering and validation work. Only `Calculate` throws `NotImplementedException("TODO: ...")` with a `// TODO:` describing the rule below. The engine turns this into a `ComponentException` error, so the skeleton runs end to end and shows `Partial`.

---

## 3. Engine algorithm (pseudo-code)

```
// Startup (once)
registry = ComponentRegistry.Create(DefaultComponents.Create())    // Failure -> abort startup
snapshot = InMemoryReferenceDataSnapshot.Create(...)               // Failure -> abort load
engine   = new CalculationEngine(registry.Value)

ComponentRegistry.Create(components):
    errors = []
    reject empty/whitespace Code                               -> InvalidComponent
    reject Layer < 1                                           -> InvalidLayer
    reject duplicate Code                                       -> DuplicateComponent
    for c, d in c.DependsOn:
        d not registered                                       -> UnknownDependency
        byCode[d].Layer > c.Layer                              -> DependencyInLaterLayer
    plan = []
    for layer in distinct(Layer) ascending:
        nodes = components in layer
        Kahn topological sort on same-layer DependsOn edges, ready-queue ordered by Code (ordinal)
        leftover nodes                                         -> DependencyCycle
        plan += sorted
    return errors.Any ? Failure(errors) : Success(new registry(plan))

// Per event
Calculate(json, snapshot):
    parsed = EventJsonParser.Parse(json)
    if parsed.IsFailure: return Rejected(eventId: null, parsed.Errors)
    return Calculate(parsed.Value, snapshot)

Calculate(request, snapshot):
    errors = RequestValidator.Validate(request, registry.RequiredDataKeys)
    if errors.Any: return Rejected(request.EventId, errors)

    months = []
    for slice in MonthSplitter.Split(request.StartDate, request.EndDate):
        results = ordered map code -> ComponentResult
        for c in registry.ExecutionPlan:
            failedDeps = [d in c.DependsOn where results[d].Status != Succeeded]
            if failedDeps.Any:
                results[c.Code] = Skipped(c, slice)
                errors += Calculation(DependencyFailed, "...depends on " + failedDeps, c.Code, slice.Key)
                continue

            ctx = new CalculationContext(request, slice, snapshot, c,
                                         results /* by code */, results.Values /* plan order */)  // read-only view
            try   outcome = c.Calculate(ctx)
            catch (Exception ex) outcome = Failure(Calculation(ComponentException, $"{ex.GetType().Name}: {ex.Message}"))

            if outcome.IsFailure:
                results[c.Code] = Failed(c, slice)
                errors += outcome.Errors stamped with { ComponentCode ??= c.Code, Month ??= slice.Key }
                continue

            raw     = outcome.Value.RawAmount
            rounded = MoneyRounding.Round(raw)                       // the ONLY rounding point
            step    = new CalculationStep(c.Code, slice.Key, outcome.Value.Formula,
                                          outcome.Value.Inputs, outcome.Value.Sources, raw, rounded)
            results[c.Code] = Succeeded(c, slice, rounded, step)

        lines      = results.Values (plan order)
        monthTotal = Σ line.Amount where Succeeded
        months    += new MonthResult(slice, lines, monthTotal, lines.All(Succeeded))

    total  = Σ months.Total
    status = months.All(IsComplete) ? Completed : Partial
    return new CalculationResult(request.EventId, status, snapshot.SnapshotId, snapshot.Version,
                                 snapshot.Currency, months, total, status == Completed, errors)
```

`MonthSplitter.Split`: `cursor = start`. Loop while `cursor <= end`: `monthEnd = last day of cursor's month`, `to = min(monthEnd, end)`, yield `new MonthSlice(cursor, to)`, `cursor = to + 1 day`.

`CalculationContext.PriorResults` returns the results whose `Layer < current.Layer`. `GetAmount(code)` returns the result only if `code ∈ current.DependsOn`.

---

## 4. Error-handling policy

| Failure | Detected by | Scope of failure | Effect |
|---|---|---|---|
| Malformed JSON, missing field, bad date, Start > End, missing required `Data` key | `EventJsonParser`, `RequestValidator` | **Event** | `Status = Rejected`. No months. `Total = 0`. Errors are `Validation`. |
| Invalid component set (duplicate, unknown or forward dependency, cycle) | `ComponentRegistry.Create` | **Startup** | No engine can be built. Errors are `Configuration`. |
| Invalid reference data (overlap, ValidTo < ValidFrom) | `InMemoryReferenceDataSnapshot.Create` | **Snapshot load** | No snapshot. Errors are `Configuration`. |
| Missing price or rule, any component `Failure` | component | **Component (that month)** | Line is `Failed`. Other independent lines still run. |
| Unexpected exception in `Calculate` | engine `try/catch` | **Component (that month)** | It is treated as `Failed` with `ComponentException`. |
| A declared dependency did not succeed | engine, before calling the component | **Dependent component** | Line is `Skipped` with `DependencyFailed`. This cascades transitively. |
| An aggregate input is missing (a vatable prior line is not `Succeeded`) | `VatComponent` via `PriorResults` | **Aggregate component** | `Failed` with `UpstreamIncomplete`. VAT is never computed on a partial base. |

Month and event: a month with any non-`Succeeded` line has `IsComplete = false`. If any month is incomplete, the event is `Partial` and `IsComplete = false`. Totals are still the sum of the successful lines, but consumers **must not** pay a `Partial` result as if it were final. The engine never converts a failure into `0`.

Exceptions are used only for programmer errors (for example, reading `Result<T>.Value` on a failure, or broken constructor invariants), never for business flow.

---

## 5. Rounding and proration rules

1. Money is `decimal` everywhere. `double` and `float` are never used.
2. Components return **unrounded** `RawAmount`. The engine calls `MoneyRounding.Round` exactly once per component per month (2 dp, `AwayFromZero`). Components never call `Math.Round`.
3. Downstream components read **rounded** amounts (`GetAmount`, `PriorResults`), so each line can be recalculated from the trace.
4. Month total = Σ rounded lines (including Vat). Event total = Σ month totals. Totals are not rounded again.
5. Percentages are fractions (`0.20`). The VAT rate is the rule `VatRate` (`0.18`), effective-dated, and looked up at `Month.From`.
6. **Proration (BaseCare only)**: `raw = Σ over price segments (rate × segmentDays / Month.DaysInMonth)`. Multiply before dividing so a full month at a single rate equals `rate` exactly. Proration uses actual calendar days. `EndDate` is inclusive.
7. **Mid-month change**: `FindCovering` returns every price segment that overlaps the slice. Each segment gets its own days, the parts are summed unrounded, and the total is rounded once. Only **prices** split the slice. **Rules** (`MunicipalityOffsetPct`, `ThirdPartyPct`) and the VAT rate (`VatRate`) use the value valid on `Month.From` for the whole slice. This is an assumption to be confirmed by the PO (`docs/analysis.md` gap 8, assumption 7).
8. **Maintenance**: not prorated. The full amount from the price valid on `Month.From` (the first covered day).
9. Effective dating: `ValidFrom` and `ValidTo` are both inclusive, and `ValidTo = null` means open-ended. Overlaps are rejected when the snapshot is loaded.
10. Negative lines (offsets) and negative totals are kept as they are, with no clamping.

Worked example (one full month): BaseCare 1000.00, Maintenance 200.00, MunicipalityOffset 20% gives -200.00, ThirdPartyCap 10% × (1000 − 200) gives -80.00, Vat 18% × 920.00 gives 165.60, and the month total is 1085.60.

---

## 6. Component rules

### 6.1 `BaseCareComponent` (fully implemented, reference implementation)

```
Code = "BaseCare", Layer = Layers.Base, DependsOn = [], IsVatable = true,
RequiredDataKeys = [DataKeys.SupportLevel]

Calculate(ctx):
    level   = ctx.Request.Data.TryGet(SupportLevel)            // guaranteed by validator; defensive Failure(MissingDataKey) otherwise
    covered = ctx.ReferenceData.PriceLists.FindCovering(BaseCareRates, level, ctx.Month.From, ctx.Month.To)
    if covered.IsFailure: return Failure(covered.Errors)       // MissingPrice; engine stamps component/month
    raw = 0
    for e in covered.Value:
        segFrom = max(e.ValidFrom, Month.From); segTo = min(e.ValidTo ?? Month.To, Month.To)
        days    = segTo.DayNumber - segFrom.DayNumber + 1
        raw    += e.Amount * days / Month.DaysInMonth
    Formula: single segment -> "3000.00 × 15 / 30"
             multi segment  -> "3000.00 × 10 / 31 + 3100.00 × 21 / 31"
    Inputs:  SupportLevel, CoveredDays, DaysInMonth, and Rate[i], Days[i] for each segment
    Sources: covered.Value.Select(e => e.ToSource())
    return Success(new ComponentAmount(raw, formula, inputs, sources))
```
It demonstrates the data-key lookup, effective-dated lookup over a range, proration, the mid-month split, the trace, and error propagation.

### 6.2 Stubs (rule to implement, in the `// TODO:`)
- **Maintenance**: `PriceLists.Find(MaintenanceRates, FacilityType, Month.From)`, giving `raw = Amount` with no proration.
- **MunicipalityOffset**: if `MunicipalityCode` is absent, `raw = 0` with Formula `"not applicable: no MunicipalityCode"` (an explicit, traced line). Otherwise `pct = Rules.Find(MunicipalityOffsetPct, code, Month.From)` and `raw = -(GetAmount(BaseCare) × pct)`.
- **ThirdPartyCap**: if `ThirdPartyCode` is absent, `raw = 0` (traced). Otherwise `pct = Rules.Find(ThirdPartyPct, code, Month.From)` and `raw = -(pct × (GetAmount(BaseCare) + GetAmount(MunicipalityOffset)))`. Note that the offset is negative, so this is the remainder after the offset.
- **Vat**: if any `PriorResults` entry has `IsVatable && Status != Succeeded`, return `Failure(UpstreamIncomplete)`. Otherwise `rate = Rules.Find(VatRate, RuleKeys.Global, Month.From)`, `base = Σ Amount of vatable Succeeded PriorResults`, and `raw = rate × base`. The trace lists each base line.

---

## 7. Extension guide: adding a component

1. Create `sealed class XxxComponent : IPaymentComponent` in `PaymentEngine.Components/<Area>/`.
2. Choose a unique `Code`, add it to `ComponentCodes`, and choose a `Layer` (use a new `Layers` constant if needed).
3. Declare **every** component whose amount you read in `DependsOn`. These may be in the same or earlier layers. If the component only aggregates earlier layers, use `PriorResults` instead, as `Vat` does.
4. Declare `RequiredDataKeys` (add new keys to `DataKeys`) and `IsVatable`.
5. Put reference data in the snapshot (add codes to `PriceListCodes` or `RuleCodes`). Always look up by date and never hard-code rates.
6. Return the **raw** amount with a formula string, the inputs and the sources. Do not round. Return `Failure` and do not throw.
7. Add one line to `DefaultComponents.Create()`.
8. Add tests: the happy path, a missing price or rule, a failed dependency (it must be skipped), a trace recalculation, and a registry test (no cycle).

`CalculationEngine`, `ComponentRegistry`, `MonthSplitter` and the parser are **not** touched. If `ComponentRegistry.Create` fails, the dependency declaration is wrong.

---

## 8. Minimum tests before merge (signatures may be empty and Skipped)
- MonthSplitter: single day, a full month, a span across a year boundary, February in leap and non-leap years, 31-day months.
- Parser and validator: invalid JSON, missing EndDate, Start > End, missing SupportLevel or FacilityType, a non-ISO date, unknown Data keys ignored.
- Registry: duplicate code, unknown dependency, forward-layer dependency, cycle, deterministic order.
- Snapshot: overlapping validity is rejected, inclusive boundaries, open-ended ValidTo.
- BaseCare: full month, partial month (15/30 at 3000 gives 1500.00), 14 days of February 2025 gives exactly half, a mid-month price change, missing price.
- Rounding: a midpoint value (x.xx5) rounds away from zero, and VAT is calculated on rounded lines.
- Error policy: BaseCare missing makes MunicipalityOffset and ThirdPartyCap Skipped and Vat Failed, Maintenance still Succeeded, and the event is Partial.
- Determinism: the same input and snapshot give identical results. A trace recalculation equals RoundedAmount.
- Worked example: total 1085.60.
