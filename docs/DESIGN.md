# Payment Calculation Engine — Design

## 1. Gaps, risks and open questions
| # | Topic | Question / risk | Assumption in the skeleton |
|---|---|---|---|
| 1 | Layer contradiction | Layer 2 is "independent", but `ThirdPartyCap` is computed from the remainder after `MunicipalityOffset`. Arbitrary or parallel order gives a wrong amount. | Explicit `Layer` + `DependsOn`, validated at startup. |
| 2 | ThirdPartyCap meaning | "Cap" implies a maximum, but the text says "percentage of the remainder". | Negative line: `-(pct × (BaseCare + MunicipalityOffset))`. PO to confirm. |
| 3 | VAT base | Do offsets and third-party participation reduce the VAT base? | VAT on net, `IsVatable` flag per component. PO to confirm. |
| 4 | Proration and mid-month change | Actual days or 30? Is `EndDate` inclusive? Which rate applies when the price changes mid-month? | Actual days, `EndDate` inclusive, only `BaseCare` is prorated and splits at price changes. PO to confirm. |
| 5 | `Data` schema, missing / overlapping price, rounding | `Data` has no schema. A silent zero would underpay. Overlapping validity ranges. Rounding. | Each component declares `RequiredDataKeys`, a missing key means `Rejected`. Missing price: error and `Partial`. Overlap: rejected at snapshot load. `decimal`, 2 dp, rounded once per component per month. |

## 2. Architecture

**Modules** (projects are named `PaymentEngine.<Module>`)
- `Domain`: immutable models and `Result<T>`.
- `Abstractions`: the contracts (`IPaymentComponent`, `IReferenceDataSnapshot`).
- `Engine`: input, month splitting, execution order, errors, and the in-memory snapshot. It does not reference `Components`.
- `Components`: one class per component.
- `Tests`: xUnit tests, which also act as the composition root.

**Data flow.** The snapshot of price lists and rules is pre-loaded, with no I/O, and the result records its version. Every line carries a `CalculationStep`: formula, inputs, sources (price list or rule, version, validity), raw amount and rounded amount.

```mermaid
flowchart LR
  J["JSON event"] --> P["Parse + Validate"]
  P -- "invalid" --> R["Rejected + errors"]
  P --> S["MonthSplitter"]
  RD["Snapshot (pre-loaded)"] --> M
  REG["Registry: Layer + DependsOn"] --> M
  S --> M["Per month: Layer 1 -> 2 -> 3"]
  M --> C["Component.Calculate -> amount + trace"]
  C --> RND["Rounding + CalculationStep"]
  RND --> OUT["CalculationResult: lines, trace, errors, status"]
```

**Errors.** Business failures flow through `Result<T>`. Invalid input gives `Rejected`. A failed component causes its dependents to be skipped, `Vat` never runs on a partial base, and the event becomes `Partial`.

**Why code components and not a Rules Engine:** logic lives in typed, tested code, and what changes (prices, percentages, VAT) lives in effective-dated data. A new component is added without touching the core.

## 3. Key alternative and estimate

| Criterion | A: Fixed layers | B: Layer + `DependsOn` (chosen) | C: Dependency graph |
|---|---|---|---|
| Handles ThirdPartyCap → MunicipalityOffset | No (hidden order or duplicated formula) | Yes, explicit and validated | Yes |
| Automatic skip of dependents on failure | No | Yes | Yes |
| Keeps the spec's 3 layers | Yes | Yes | No |

**Decision: B.** It keeps the business vocabulary and makes the one real contradiction explicit and validated. Moving to C later only means dropping `Layer`.

| Estimate, 3 developers (person-weeks) | Without AI | With AI tools |
|---|---|---|
| Contracts, engine core, registry, error model | 2 | 1.5 |
| Reference-data snapshot: loader, validation, versioning | 2 | 1.5 |
| 5 components with real rules + trace | 2.5 | 1.5 |
| Input parsing, `Data` schema validation | 1 | 0.5 |
| Test harness: golden files, boundary and trace-recalculation tests | 2 | 1.5 |
| CI, docs, PO clarification loop | 1 | 1 |
| Production hardening: logging, performance, security, code review | 1 | 0.5 |
| Buffer (20%) | 2 | 1.5 |
| **Total** | **12–14 ≈ 5–6 calendar weeks** | **9–10 ≈ 4 calendar weeks** |

AI tools shorten writing and tests, not the clarification loops with the PO (rows 2–4), which are the main risk. Assumptions: 3 developers at about 75% development time, and PO sign-off on rows 2–4 in week one.
