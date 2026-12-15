# Test Plan - Payment Calculation Engine

Sources: `docs/contracts.md` (section 8 minimum tests), `docs/DESIGN.md`, `docs/analysis.md` (assumptions 1-25). Tests live in `tests/PaymentEngine.Tests` (xUnit, no I/O, in-memory snapshot, fake components in `Support/TestSupport.cs`).

## Conventions
- Test names follow `Method_Scenario_ExpectedResult`. One test class per unit under test.
- Every test carries `[Trait("TestId", "<ID>")]`, so an ID maps to exactly one method (last column). Run one with `dotnet test --filter "TestId=BC-05"`.
- Implemented = real and passing. Planned = a `[Fact(Skip = "TODO: ...")]` signature with an empty body, reported as Skipped.
- Priority: **P0 = blocker for merge**, P1 = should be done before release, P2 = nice to have.
- A planned P0 whose reason is "blocked until stub is implemented" can only be implemented once the developer replaces the `NotImplementedException` in that component. The developer who implements the component owns turning its tests on.

## Merge gate
Merge to production requires: every P0 row Implemented and passing, `dotnet build PaymentEngine.sln -warnaserror` green, zero failed tests, and no Skipped test that is P0. Current state: 48 of 63 P0 rows are Implemented. The 15 Planned P0 rows all depend on the four stub components (13 component rows plus 2 end-to-end rows); see "P0 gaps" below. **The merge gate is not yet met.**

## Scenario catalog
| ID | Area | Scenario | Expected | Priority | Status | Test method |
|---|---|---|---|---|---|---|
| SPL-01 | MonthSplitter | Period of one day (StartDate == EndDate) | One slice, CoveredDays = 1 | P0 | Implemented | `MonthSplitterTests.Split_SingleDay_ReturnsOneOneDaySlice` |
| SPL-02 | MonthSplitter | Period equals one full calendar month | One slice, IsFullMonth = true | P0 | Implemented | `MonthSplitterTests.Split_FullSingleMonth_ReturnsOneFullMonthSlice` |
| SPL-03 | MonthSplitter | Period inside a single month | One partial slice with exact From/To | P1 | Implemented | `MonthSplitterTests.Split_PeriodInsideOneMonth_ReturnsOnePartialSlice` |
| SPL-04 | MonthSplitter | Partial first and last month across three months | Three slices (22, 28, 5 days) | P0 | Implemented | `MonthSplitterTests.Split_PartialFirstAndLastMonth_ReturnsThreeSlices` |
| SPL-05 | MonthSplitter | February in a leap year | DaysInMonth = 29, full month | P0 | Implemented | `MonthSplitterTests.Split_LeapYearFebruary_Has29Days` |
| SPL-06 | MonthSplitter | February in a non-leap year | DaysInMonth = 28, full month | P0 | Implemented | `MonthSplitterTests.Split_NonLeapYearFebruary_Has28Days` |
| SPL-07 | MonthSplitter | Period spanning a year boundary | Slices 2024-12 and 2025-01 | P0 | Implemented | `MonthSplitterTests.Split_YearBoundary_ReturnsSlicesInBothYears` |
| SPL-08 | MonthSplitter | 30 vs 31 day months in one period | Actual month lengths used | P1 | Implemented | `MonthSplitterTests.Split_30And31DayMonths_UsesActualMonthLengths` |
| SPL-09 | MonthSplitter | StartDate > EndDate passed directly | ArgumentException (precondition; event is rejected earlier by VAL-01) | P1 | Implemented | `MonthSplitterTests.Split_StartAfterEnd_ThrowsArgumentException` |
| SPL-10 | MonthSplitter | Several periods (theory) | Slices contiguous, cover every day, never cross a month | P1 | Implemented | `MonthSplitterTests.Split_VariousPeriods_SlicesAreContiguousAndCoverEveryDay` |
| SPL-11 | MonthSplitter | EndDate = DateOnly.MaxValue | Terminates, no overflow | P2 | Implemented | `MonthSplitterTests.Split_EndAtDateOnlyMaxValue_Terminates` |
| RND-01 | MoneyRounding | Positive midpoint (x.xx5) | Rounds away from zero | P0 | Implemented | `MoneyRoundingTests.Round_MidpointPositive_RoundsAwayFromZero` |
| RND-02 | MoneyRounding | Negative midpoint | Rounds away from zero (-0.125 gives -0.13) | P0 | Implemented | `MoneyRoundingTests.Round_MidpointNegative_RoundsAwayFromZero` |
| RND-03 | MoneyRounding | Below and above midpoint | Nearest 2 dp | P1 | Implemented | `MoneyRoundingTests.Round_BelowAndAboveMidpoint_RoundsToNearest` |
| BC-01 | BaseCare | Full month at a single rate | Raw = rate, formula "3000.00 x 31 / 31" | P0 | Implemented | `BaseCareComponentTests.Calculate_FullMonth_ReturnsFullRate` |
| BC-02 | BaseCare | Partial month (15 of 30 days) | 1500.00, trace inputs CoveredDays/DaysInMonth | P0 | Implemented | `BaseCareComponentTests.Calculate_PartialMonth_ProratesByDays` |
| BC-03 | BaseCare | 14 days of February 2025 | Exactly half of the rate | P0 | Implemented | `BaseCareComponentTests.Calculate_FebruaryNonLeapFourteenDays_ReturnsExactlyHalf` |
| BC-04 | BaseCare | Full leap-year February | Full rate, DaysInMonth = 29 | P1 | Implemented | `BaseCareComponentTests.Calculate_LeapFebruaryFullMonth_ReturnsFullRate` |
| BC-05 | BaseCare | Price changes mid-month | Segments prorated separately, summed unrounded (3067.74 after rounding), two sources | P0 | Implemented | `BaseCareComponentTests.Calculate_PriceChangesMidMonth_SplitsByEffectiveDates` |
| BC-06 | BaseCare | Unknown SupportLevel (no price) | Failure MissingPrice, no exception | P0 | Implemented | `BaseCareComponentTests.Calculate_NoPriceForSupportLevel_ReturnsMissingPriceFailure` |
| BC-07 | BaseCare | Price starts after slice start (gap) | Failure MissingPrice | P0 | Implemented | `BaseCareComponentTests.Calculate_PriceStartsAfterSliceStart_ReturnsMissingPriceFailure` |
| BC-08 | BaseCare | Successful calculation trace | Inputs (level, rate, days) and source id/version/validity present | P0 | Implemented | `BaseCareComponentTests.Calculate_Success_ReturnsTraceWithInputsAndSource` |
| BC-09 | BaseCare | Recalculate from trace inputs | Sum of Rate[i] x Days[i] / DaysInMonth equals RawAmount | P0 | Implemented | `BaseCareComponentTests.Calculate_TraceInputs_RecalculateToRawAmount` |
| BC-10 | BaseCare | SupportLevel absent from Data (direct call) | Failure MissingDataKey | P1 | Implemented | `BaseCareComponentTests.Calculate_MissingSupportLevelKey_ReturnsMissingDataKeyFailure` |
| BC-11 | BaseCare | Price ValidTo equals last day of slice | Boundary day included | P1 | Implemented | `BaseCareComponentTests.Calculate_PriceValidToEqualsLastDayOfSlice_IncludesBoundaryDay` |
| BC-12 | BaseCare | Component metadata | Code, Layer 1, no dependencies, vatable, requires SupportLevel | P1 | Implemented | `BaseCareComponentTests.Properties_DefaultInstance_MatchContract` |
| BC-13 | BaseCare | Three price segments in one month | All segments summed unrounded | P2 | Planned | `BaseCareComponentTests.Calculate_ThreePriceSegmentsInOneMonth_SumsAllSegments` |
| BC-14 | BaseCare | Rate with more than 5 decimals (1234.5678912) | Trace Rate[0] and formula keep full precision; recalculating from the trace equals RawAmount | P1 | Implemented | `BaseCareComponentTests.Calculate_RateWithMoreThanFiveDecimals_TraceKeepsFullPrecisionAndRecalculatesToRaw` |
| MNT-01 | Maintenance | Full month | Fixed amount by FacilityType | P0 | Planned | `MaintenanceComponentTests.Calculate_FullMonth_ReturnsPriceAmount` |
| MNT-02 | Maintenance | Partial month | Not prorated | P0 | Planned | `MaintenanceComponentTests.Calculate_PartialMonth_IsNotProrated` |
| MNT-03 | Maintenance | Price changes mid-month | Price valid on first covered day | P1 | Planned | `MaintenanceComponentTests.Calculate_PriceChangesMidMonth_UsesPriceOnFirstCoveredDay` |
| MNT-04 | Maintenance | Unknown FacilityType | Failure MissingPrice | P0 | Planned | `MaintenanceComponentTests.Calculate_UnknownFacilityType_ReturnsMissingPriceFailure` |
| MUN-01 | MunicipalityOffset | 20% of BaseCare 1000 | -200.00 | P0 | Planned | `MunicipalityOffsetComponentTests.Calculate_TwentyPercent_ReturnsNegativeShareOfBaseCare` |
| MUN-02 | MunicipalityOffset | No MunicipalityCode in Data | 0.00 line, formula "not applicable" | P0 | Planned | `MunicipalityOffsetComponentTests.Calculate_NoMunicipalityCode_ReturnsZeroTracedLine` |
| MUN-03 | MunicipalityOffset | 0% rule | 0.00 | P1 | Planned | `MunicipalityOffsetComponentTests.Calculate_ZeroPercent_ReturnsZero` |
| MUN-04 | MunicipalityOffset | 100% rule | -BaseCare | P1 | Planned | `MunicipalityOffsetComponentTests.Calculate_HundredPercent_ReturnsMinusBaseCare` |
| MUN-05 | MunicipalityOffset | Unknown MunicipalityCode | Failure MissingRule | P0 | Planned | `MunicipalityOffsetComponentTests.Calculate_UnknownMunicipalityCode_ReturnsMissingRuleFailure` |
| TPC-01 | ThirdPartyCap | 10% of remainder (1000 - 200) | -80.00 (worked example) | P0 | Planned | `ThirdPartyCapComponentTests.Calculate_TenPercentOfRemainder_ReturnsMinus80ForWorkedExample` |
| TPC-02 | ThirdPartyCap | No ThirdPartyCode in Data | 0.00 line, traced | P0 | Planned | `ThirdPartyCapComponentTests.Calculate_NoThirdPartyCode_ReturnsZeroTracedLine` |
| TPC-03 | ThirdPartyCap | Zero remainder | 0.00 | P1 | Planned | `ThirdPartyCapComponentTests.Calculate_ZeroRemainder_ReturnsZero` |
| TPC-04 | ThirdPartyCap | Negative remainder (offset above 100%) | Reported as is, no clamping | P1 | Planned | `ThirdPartyCapComponentTests.Calculate_NegativeRemainder_IsNotClamped` |
| TPC-05 | ThirdPartyCap | Missing rule | Failure MissingRule | P0 | Planned | `ThirdPartyCapComponentTests.Calculate_MissingRule_ReturnsMissingRuleFailure` |
| VAT-01 | Vat | Vatable lines 1000, 200, -200, -80 | 18% x 920.00 = 165.60 | P0 | Planned | `VatComponentTests.Calculate_VatableLines_Returns18PercentOfRoundedSum` |
| VAT-02 | Vat | Nothing vatable | 0.00 | P1 | Planned | `VatComponentTests.Calculate_NothingVatable_ReturnsZero` |
| VAT-03 | Vat | A vatable prior line failed or skipped | Failure UpstreamIncomplete (never VAT on a partial base) | P0 | Planned | `VatComponentTests.Calculate_VatableLineNotSucceeded_ReturnsUpstreamIncomplete` |
| VAT-04 | Vat | VatRate changes between months | Rate valid on Month.From is used | P1 | Planned | `VatComponentTests.Calculate_RateChangesMidPeriod_UsesRateValidOnMonthStart` |
| VAT-05 | Vat | No VatRate rule | Failure MissingRule | P0 | Planned | `VatComponentTests.Calculate_MissingVatRule_ReturnsMissingRuleFailure` |
| VAT-06 | Vat | Lines with sub-cent raw values | Base is the sum of rounded lines | P0 | Planned | `VatComponentTests.Calculate_PriorLines_UsesRoundedAmountsNotRaw` |
| VAT-07 | Vat | Non-vatable line present | Excluded from base | P1 | Planned | `VatComponentTests.Calculate_NonVatableLines_AreExcludedFromBase` |
| PRS-01 | EventJsonParser | Valid event | Request with all fields, Data scalars as invariant strings | P0 | Implemented | `EventJsonParserTests.Parse_ValidEvent_ReturnsRequest` |
| PRS-02 | EventJsonParser | Malformed or empty JSON | InvalidJson, no exception | P0 | Implemented | `EventJsonParserTests.Parse_InvalidJson_ReturnsInvalidJson` |
| PRS-03 | EventJsonParser | EndDate missing or null | MissingField | P0 | Implemented | `EventJsonParserTests.Parse_MissingEndDate_ReturnsMissingField` |
| PRS-04 | EventJsonParser | Non-ISO date | InvalidDate | P0 | Implemented | `EventJsonParserTests.Parse_NonIsoDate_ReturnsInvalidDate` |
| PRS-05 | EventJsonParser | Data missing, null or not an object | MissingField | P1 | Planned | `EventJsonParserTests.Parse_MissingDataObject_ReturnsMissingField` |
| PRS-06 | EventJsonParser | Unknown extra fields | Ignored | P1 | Planned | `EventJsonParserTests.Parse_UnknownExtraFields_AreIgnored` |
| PRS-07 | EventJsonParser | Numeric/boolean Data values (wrong type vs string) | Stored as invariant strings | P1 | Planned | `EventJsonParserTests.Parse_NumericAndBooleanDataValues_StoredAsInvariantStrings` |
| PRS-08 | EventJsonParser | Lowercase property names | MissingField (case-sensitive) | P2 | Planned | `EventJsonParserTests.Parse_LowercasePropertyNames_ReturnsMissingField` |
| PRS-09 | EventJsonParser | null value inside Data | Treated as absent key | P2 | Planned | `EventJsonParserTests.Parse_NullDataValue_TreatedAsAbsentKey` |
| PRS-10 | EventJsonParser | Root is array or scalar | InvalidJson | P2 | Planned | `EventJsonParserTests.Parse_NonObjectRoot_ReturnsInvalidJson` |
| VAL-01 | RequestValidator | StartDate > EndDate | InvalidPeriod | P0 | Implemented | `RequestValidatorTests.Validate_StartAfterEnd_ReturnsInvalidPeriod` |
| VAL-02 | RequestValidator | SupportLevel missing | MissingDataKey | P0 | Implemented | `RequestValidatorTests.Validate_MissingSupportLevel_ReturnsMissingDataKey` |
| VAL-03 | RequestValidator | FacilityType missing | MissingDataKey | P0 | Implemented | `RequestValidatorTests.Validate_MissingFacilityType_ReturnsMissingDataKey` |
| VAL-04 | RequestValidator | Required key present but blank | MissingDataKey | P1 | Planned | `RequestValidatorTests.Validate_EmptyRequiredValue_ReturnsMissingDataKey` |
| VAL-05 | RequestValidator | Blank EventId | MissingField | P1 | Planned | `RequestValidatorTests.Validate_EmptyEventId_ReturnsMissingField` |
| VAL-06 | RequestValidator | Unknown Data keys | No errors | P1 | Planned | `RequestValidatorTests.Validate_UnknownDataKeys_ReturnsNoErrors` |
| VAL-07 | RequestValidator | Several problems at once | All errors returned | P2 | Planned | `RequestValidatorTests.Validate_MultipleProblems_ReturnsAllErrors` |
| VAL-08 | RequestValidator | StartDate == EndDate | No errors (one-day period is valid) | P1 | Implemented | `RequestValidatorTests.Validate_StartEqualsEnd_ReturnsNoErrors` |
| SNP-01 | InMemoryReferenceDataSnapshot | Overlapping validity for same code and key | OverlappingValidity at load | P0 | Implemented | `InMemoryReferenceDataSnapshotTests.Create_OverlappingValidity_ReturnsOverlappingValidity` |
| SNP-02 | InMemoryReferenceDataSnapshot | ValidFrom and ValidTo boundaries | Both inclusive | P0 | Implemented | `InMemoryReferenceDataSnapshotTests.Find_ValidFromAndValidToBoundaries_AreInclusive` |
| SNP-03 | InMemoryReferenceDataSnapshot | Open-ended ValidTo | Covers any later date | P1 | Planned | `InMemoryReferenceDataSnapshotTests.Find_OpenEndedValidTo_CoversFutureDates` |
| SNP-04 | InMemoryReferenceDataSnapshot | ValidTo before ValidFrom | InvalidReferenceData | P1 | Implemented | `InMemoryReferenceDataSnapshotTests.Create_ValidToBeforeValidFrom_ReturnsInvalidReferenceData` |
| SNP-05 | InMemoryReferenceDataSnapshot | No entry for the date | Failure MissingPrice, not exception | P0 | Implemented | `InMemoryReferenceDataSnapshotTests.Find_NoEntryForDate_ReturnsMissingPriceNotException` |
| SNP-06 | InMemoryReferenceDataSnapshot | FindCovering with a gap | Failure MissingPrice | P0 | Implemented | `InMemoryReferenceDataSnapshotTests.FindCovering_GapBetweenEntries_ReturnsMissingPrice` |
| SNP-07 | InMemoryReferenceDataSnapshot | FindCovering with adjacent entries | Both returned ordered by ValidFrom | P1 | Planned | `InMemoryReferenceDataSnapshotTests.FindCovering_AdjacentEntries_ReturnsBothOrderedByValidFrom` |
| SNP-08 | InMemoryReferenceDataSnapshot | Blank snapshot id, version or currency | InvalidReferenceData | P2 | Planned | `InMemoryReferenceDataSnapshotTests.Create_BlankSnapshotHeader_ReturnsInvalidReferenceData` |
| SNP-09 | InMemoryReferenceDataSnapshot | Open-ended entry followed by a later entry | OverlappingValidity | P1 | Planned | `InMemoryReferenceDataSnapshotTests.Create_OpenEndedEntryFollowedByLaterEntry_ReturnsOverlap` |
| SNP-10 | InMemoryReferenceDataSnapshot | Rule lookup with no rule | Failure MissingRule | P1 | Planned | `InMemoryReferenceDataSnapshotTests.RuleFind_NoRuleForDate_ReturnsMissingRule` |
| SNP-11 | InMemoryReferenceDataSnapshot | Blank price list code or key | InvalidReferenceData | P2 | Planned | `InMemoryReferenceDataSnapshotTests.Create_EmptyCodeOrKey_ReturnsInvalidReferenceData` |
| SNP-12 | InMemoryReferenceDataSnapshot | Adjacent ranges (ValidTo + 1 day == next ValidFrom) | Accepted, not an overlap | P1 | Implemented | `InMemoryReferenceDataSnapshotTests.Create_AdjacentRangesWithoutOverlap_Succeeds` |
| REG-01 | ComponentRegistry | Duplicate component code | DuplicateComponent (Configuration) | P0 | Implemented | `ComponentRegistryTests.Create_DuplicateCode_ReturnsDuplicateComponent` |
| REG-02 | ComponentRegistry | Unknown dependency | UnknownDependency | P0 | Implemented | `ComponentRegistryTests.Create_UnknownDependency_ReturnsUnknownDependency` |
| REG-03 | ComponentRegistry | Dependency in a later layer | DependencyInLaterLayer | P0 | Implemented | `ComponentRegistryTests.Create_DependencyInLaterLayer_ReturnsDependencyInLaterLayer` |
| REG-04 | ComponentRegistry | Same-layer cycle | DependencyCycle | P0 | Implemented | `ComponentRegistryTests.Create_SameLayerCycle_ReturnsDependencyCycle` |
| REG-05 | ComponentRegistry | Registration order shuffled | Identical ExecutionPlan (layer, topological, Code) | P0 | Implemented | `ComponentRegistryTests.Create_ShuffledInput_ProducesSameExecutionPlan` |
| REG-06 | ComponentRegistry | Layer below 1 | InvalidLayer | P1 | Implemented | `ComponentRegistryTests.Create_LayerBelowOne_ReturnsInvalidLayer` |
| REG-07 | ComponentRegistry | Extra component added to DefaultComponents | Planned in layer order, no engine change | P0 | Implemented | `ComponentRegistryTests.Create_DefaultComponentsPlusExtraComponent_PlansAllWithoutEngineChange` |
| REG-08 | ComponentRegistry | DefaultComponents set | Valid, documented order, required keys FacilityType + SupportLevel | P0 | Implemented | `ComponentRegistryTests.Create_DefaultComponents_ValidWithDocumentedOrderAndRequiredKeys` |
| REG-09 | ComponentRegistry | Null element in the component list | ArgumentException (ParamName components), not a Result failure | P1 | Implemented | `ComponentRegistryTests.Create_NullElementInComponentList_ThrowsArgumentException` |
| ARC-01 | Architecture | Engine assembly references | Does not reference PaymentEngine.Components | P1 | Implemented | `ComponentRegistryTests.EngineAssembly_DoesNotReferenceComponentsAssembly` |
| ENG-01 | CalculationEngine | Happy path, one month, fake components in 3 layers | Completed, lines in plan order, total 118.00 | P0 | Implemented | `CalculationEngineTests.Calculate_FakeComponentsOneMonth_ReturnsCompletedWithLinesAndTotal` |
| ENG-02 | CalculationEngine | Multi-month period | One MonthResult per slice, event total is the sum | P0 | Implemented | `CalculationEngineTests.Calculate_MultiMonthPeriod_ReturnsOneMonthResultPerSlice` |
| ENG-03 | CalculationEngine | Raw amount with many decimals | Rounded once, away from zero; raw kept in trace | P0 | Implemented | `CalculationEngineTests.Calculate_RawAmountWithManyDecimals_RoundsOnceAwayFromZero` |
| ENG-04 | CalculationEngine | Component throws | ComponentException captured with component and month; dependent Skipped and not called; independent line succeeds; Partial | P0 | Implemented | `CalculationEngineTests.Calculate_ComponentThrows_CapturesErrorAndSkipsDependents` |
| ENG-05 | CalculationEngine | Component returns Failure without component/month | Engine stamps ComponentCode and Month | P0 | Implemented | `CalculationEngineTests.Calculate_ComponentReturnsFailure_StampsComponentAndMonth` |
| ENG-06 | CalculationEngine | BaseCare missing price with real BaseCare + fakes | Offset Skipped, Vat-like Failed, independent line Succeeded, Partial | P0 | Implemented | `CalculationEngineTests.Calculate_BaseCareMissingPrice_SkipsDependentsAndFailsAggregate` |
| ENG-07 | CalculationEngine | Layer N visibility | Component sees only results of layers < N | P0 | Implemented | `CalculationEngineTests.Calculate_LaterLayerComponent_SeesOnlyEarlierLayerResults` |
| ENG-08 | CalculationEngine | Downstream reads | Dependents and aggregates read rounded amounts | P0 | Implemented | `CalculationEngineTests.Calculate_DownstreamComponents_ReadRoundedAmounts` |
| ENG-09 | CalculationEngine | Registration order shuffled | Result identical (determinism) | P1 | Implemented | `CalculationEngineTests.Calculate_RegistrationOrderShuffled_ReturnsIdenticalResult` |
| ENG-10 | CalculationEngine | Same input twice | Identical result | P1 | Implemented | `CalculationEngineTests.Calculate_SameInputTwice_ReturnsIdenticalResult` |
| ENG-11 | CalculationEngine | Invalid JSON through the engine | Rejected, no months, total 0, EventId null | P0 | Implemented | `CalculationEngineTests.Calculate_InvalidJson_ReturnsRejectedWithoutMonths` |
| ENG-12 | CalculationEngine | StartDate > EndDate through the engine | Rejected with InvalidPeriod | P0 | Implemented | `CalculationEngineTests.Calculate_StartAfterEnd_ReturnsRejectedWithInvalidPeriod` |
| ENG-13 | CalculationEngine | Required Data key missing through the engine | Rejected with MissingDataKey | P0 | Implemented | `CalculationEngineTests.Calculate_MissingRequiredDataKey_ReturnsRejectedWithMissingDataKey` |
| ENG-14 | CalculationEngine | Unknown Data keys | Ignored, Completed | P1 | Implemented | `CalculationEngineTests.Calculate_UnknownDataKeys_AreIgnored` |
| ENG-15 | CalculationEngine | Failure in one month of three | Other months still calculated, Partial | P1 | Implemented | `CalculationEngineTests.Calculate_FailureInOneMonth_OtherMonthsStillCalculated` |
| ENG-16 | CalculationEngine | Result metadata | EventId, SnapshotId, Version, Currency echoed | P1 | Implemented | `CalculationEngineTests.Calculate_Result_EchoesEventIdAndSnapshotMetadata` |
| ENG-17 | CalculationEngine | GetAmount of an undeclared dependency | Failure UndeclaredDependency | P1 | Implemented | `CalculationEngineTests.Calculate_UndeclaredDependencyRead_FailsWithUndeclaredDependency` |
| ENG-18 | CalculationEngine | Chain A fails, B depends A, C depends B | B and C Skipped (transitive) | P1 | Implemented | `CalculationEngineTests.Calculate_FailedComponent_SkipsDependentsTransitively` |
| ENG-19 | CalculationEngine | Null request or snapshot | ArgumentNullException | P2 | Planned | `CalculationEngineTests.Calculate_NullArguments_ThrowArgumentNullException` |
| ENG-20 | CalculationEngine | Negative net total | Reported as is, no clamping | P1 | Implemented | `CalculationEngineTests.Calculate_NegativeNetTotal_IsReportedWithoutClamping` |
| ENG-21 | CalculationEngine | Component throws | ComponentException message starts with the exception type name and keeps the original message | P1 | Implemented | `CalculationEngineTests.Calculate_ComponentThrows_MessageStartsWithExceptionTypeName` |
| ENG-22 | CalculationEngine | Component returns null | Failed line, ComponentException with component and month, dependents Skipped | P1 | Implemented | `CalculationEngineTests.Calculate_ComponentReturnsNull_BecomesComponentExceptionFailure` |
| TRC-01 | Transparency | Every succeeded line | Has a Step with component, month, formula, Raw and Rounded | P0 | Implemented | `CalculationEngineTests.Calculate_SucceededLines_HaveTraceStepMatchingAmount` |
| TRC-02 | Transparency | Totals | Month total = sum of lines, event total = sum of months | P0 | Implemented | `CalculationEngineTests.Calculate_Totals_EqualSumOfSucceededLinesPerMonthAndEvent` |
| TRC-03 | Transparency | BaseCare partial month via engine | Trace has formula, inputs, source id and version | P0 | Implemented | `CalculationEngineTests.Calculate_BaseCarePartialMonth_TraceHasComponentMonthFormulaInputsAndSources` |
| E2E-01 | End to end | Worked example from contracts section 5 | Total 1085.60 | P0 | Planned | `EndToEndCalculationTests.Calculate_WorkedExample_TotalIs1085_60` |
| E2E-02 | End to end | BaseCare missing with real components | Offsets Skipped, Vat Failed, Maintenance Succeeded, Partial | P0 | Planned | `EndToEndCalculationTests.Calculate_BaseCareMissing_OffsetsSkippedVatFailedMaintenanceSucceeds_Partial` |
| E2E-03 | End to end | MunicipalityOffset fails | ThirdPartyCap Skipped | P1 | Planned | `EndToEndCalculationTests.Calculate_MunicipalityOffsetFails_ThirdPartyCapSkipped` |
| E2E-04 | End to end | Several months with a price change | Rounded per month, no drift | P1 | Planned | `EndToEndCalculationTests.Calculate_MultiMonthWithPriceChange_RoundsPerMonthWithoutDrift` |
| E2E-05 | End to end | Golden-file events | Match PO-approved expectations | P2 | Planned | `EndToEndCalculationTests.Calculate_GoldenFileEvents_MatchExpectedResults` |
| E2E-06 | End to end | samples/event.json with DefaultComponents and a seeded BaseCare price (smoke) | Not Rejected; BaseCare Succeeded with trace for 2025-01 (2129.03) and 2025-02 (1500.00). **Expected to change when the stubs are implemented**; asserts only stable facts, not Partial or the other lines | P1 | Implemented | `EndToEndCalculationTests.SampleEvent_RunsEndToEnd_ReturnsPartialWithBaseCareSucceeded` |

## P0 gaps (Planned, block the merge)
- **Stub components (blocked on developer):** MNT-01, MNT-02, MNT-04, MUN-01, MUN-02, MUN-05, TPC-01, TPC-02, TPC-05, VAT-01, VAT-03, VAT-05, VAT-06. Maintenance, MunicipalityOffset, ThirdPartyCap and Vat throw `NotImplementedException`.
- **End to end (blocked on the same stubs):** E2E-01 (worked example, total 1085.60), E2E-02 (error policy with the real components). The error policy is already proven with fakes by ENG-04 and ENG-06.
- **Closed:** PRS-01 to PRS-04, VAL-01 to VAL-03, SNP-01, SNP-02, SNP-05 and SNP-06 are now Implemented (they need no stubs). Extra rows added for recent fixes: BC-14, REG-09, ENG-21, ENG-22; smoke test E2E-06 (expected to change once stubs exist).

## Assumptions the tests pin down (need PO confirmation, see `docs/analysis.md`)
- Proration by actual days, EndDate inclusive (BC-02, BC-03, SPL-*).
- Mid-month price change splits the slice, parts summed unrounded and rounded once (BC-05).
- Rounding 2 dp AwayFromZero, once per component per month, in the engine only (RND-*, ENG-03, ENG-08).
- ThirdPartyCap is a percentage of the remainder after the offset, as a negative line (TPC-01, E2E-01).
- A failed component fails only itself; dependents are Skipped; Vat fails with UpstreamIncomplete; the event is Partial (ENG-04, ENG-06, E2E-02).
- Maintenance is not prorated and uses the price on the first covered day (MNT-02, MNT-03).

## Out of scope
Persistence, Web API, UI, deduplication of EventId, concurrency and performance (analysis risk R12).
