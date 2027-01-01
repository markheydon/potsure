# Data model: Detect recurring patterns

**Feature**: `002-detect-recurring-patterns` | **Date**: 2027-01-01

This slice adds one durable collection to the existing per-user state document and introduces a set of pure domain value types. Everything else in the slice is a **read model** produced by a detection run and discarded when the run ends (FR-046, FR-048).

## Durable state

### UserIdentifiedLine (new, durable)

A line the user recorded by hand because the imported history was too short for reliable automatic detection (FR-033). It is stored in the existing encrypted per-owner user-state document alongside the imported transactions.

| Field | Type | Rules |
|-------|------|-------|
| `Id` | `Guid` | Primary key |
| `OwnerKey` | `string` | Tenancy scope, matching every other entity |
| `Label` | `string` | Counterparty or source description the user typed. Trimmed; must not be empty |
| `Direction` | `RecurringDirection` | `Incoming` or `Outgoing`. Exactly one per line |
| `Cadence` | `RecurrenceCadence` | The cadence the user chose. `Irregular` is a valid choice (FR-057) |
| `AmountBehaviour` | `RecurringAmountBehaviour` | `Fixed` or `Variable`. Required from the user (FR-039) |
| `FixedAmount` | `decimal?` | Set when `AmountBehaviour` is `Fixed`; null otherwise |
| `TypicalAmount` | `decimal?` | The user's own estimate when `AmountBehaviour` is `Variable`; null otherwise |
| `HistoryWindowStart` | `DateOnly?` | Optional. Both window fields are null when the user supplied no window (FR-040) |
| `HistoryWindowEnd` | `DateOnly?` | Optional. Must be null when `HistoryWindowStart` is null |
| `CreatedAt` | `DateTimeOffset` | Set on save |

**Validation**:

- `Cadence` and `AmountBehaviour` are always required (FR-039). A line without them is rejected on save.
- The history window is optional. When it is absent the line is displayed as having **no history window** and as **identified by the user** (FR-040). The app never displays a window the user did not supply.
- When the window is present, `HistoryWindowEnd` must not precede `HistoryWindowStart`.
- A `Fixed` line must carry a `FixedAmount`; a `Variable` line must carry a `TypicalAmount`.

**Relationships**: none. A user-identified line stands alone; it references no transaction and no detected line.

**State transitions**: none beyond create and update. A line may be edited to correct its cadence or amount behaviour (FR-035). It may be removed at the user's request.

**Persistence note**: the user-state document schema version moves from 3 to 4, adding the `UserIdentifiedLines` collection. Four concrete touch points are required:

| Touch point | Change |
|-------------|--------|
| `src/Potsure.Data/Documents/UserStateDocument.cs` | `CurrentSchemaVersion` 3 to 4; add the `UserIdentifiedLines` collection and its initialiser |
| `src/Potsure.Infrastructure/Persistence/DocumentSchemaMigrator.cs` | Add an `ApplyVersion3To4` step and the `document.SchemaVersion < 4` guard, following the established `ApplyVersion0To1` pattern. **Bumping the constant alone is not sufficient**: without this step an existing version 3 document loads as version 3 and is then re-saved as version 4 with the collection left null, so the new collection never initialises |
| `src/Potsure.Infrastructure/Persistence/PotsureUserStateContext.cs` | Add a `DocumentSet<UserIdentifiedLineEntity> UserIdentifiedLines` property alongside the existing sets, and clear the new collection in `ClearAllFinancialData()` alongside the other collections |
| `src/Potsure.Infrastructure/Features/Export/ExportSnapshotBuilder.cs` | Decide whether user-identified lines are included in the export snapshot. The export currently enumerates `Transactions`, `IncomeSources`, `RecurringExpenses` and `Assignments`. A user-identified line is user-supplied plan data, so it belongs in the export for completeness; the decision is recorded here so it is not silently omitted |

**Deletion coverage**: the new collection lives inside the same encrypted per-owner document as the rest of the financial data, and `UserDataDeletionService` deletes that document as a whole, so the collection is covered **by construction**. `UserDataDeletionTests` verifies whole-blob deletion and owner isolation; it would pass identically whether or not the new collection existed, so it is **not** evidence for per-collection coverage. A separate test seeds a user-identified line, deletes the owner's data, and asserts the collection is empty.

### Why nothing else is stored

Detection is **read-only** with respect to imported transactions (FR-028). It creates no confirmed or rejected state (FR-024), assigns no category, pot or tag (FR-027), and creates no live balance (FR-029). A detection run's suggestions are re-derived from the same imported transactions in a fraction of a second, so persisting them would duplicate financial data without benefit and would raise a retention question the slice does not need.

## Domain value types (pure, in `Potsure.Recurrence`)

These are the vocabulary the detector produces. They are not entities and are not written to any document.

### RecurringDirection

| Value | Meaning |
|-------|---------|
| `Incoming` | Money entered the account |
| `Outgoing` | Money left the account |

Every recurring line has exactly one direction. Income and expense are the same shape with opposite directions, which is what makes the detector symmetric (FR-001).

### RecurrenceCadence

| Value | Meaning |
|-------|---------|
| `Daily` | Every day |
| `Weekly` | Every week, on the same weekday |
| `Fortnightly` | Every two weeks, on the same weekday |
| `Monthly` | Once a month, anchored to a day of the month, tolerating drift |
| `BiMonthly` | Every two months, anchored to a day of the month |
| `SemiMonthly` | Twice a month, on two days of the month |
| `Quarterly` | Every three months, anchored to a day of the month |
| `Annually` | Every year, anchored to a day of the month |
| `Irregular` | No stable spacing |
| `Bounded` | A stated interval for a stated number of occurrences within a stated period |

`Bounded` covers a pay-in-three style arrangement (FR-010). It carries the arrangement's amount, interval, occurrence count and start and end dates.

**Placement**: `RecurrenceCadence` lives in `Potsure.Budgeting` alongside the retained legacy `IncomeCadence` and `ExpenseCadence`, because `Potsure.Recurrence` already references `Potsure.Budgeting` for `TransactionKind` and that project reference must stay. `Potsure.Web` reaches it transitively through `Potsure.Infrastructure`, so no project reference changes are needed. The new enum is introduced **alongside** the legacy enums rather than replacing them, because the legacy enums are typed onto the persisted `IncomeSourceEntity` and `RecurringExpenseEntity` rows.

### RecurringAmountBehaviour

| Value | Meaning |
|-------|---------|
| `Fixed` | The amount is stable; the observed amount is shown (FR-007) |
| `Variable` | The amount varies; a typical amount and an observed spread are shown (FR-008) |

This axis is independent of cadence. A line with stable amounts and irregular dates is `Fixed` with an `Irregular` or otherwise irregular cadence and is **never** labelled variable-amount (FR-009).

### RecurringLifecycle

| Value | Meaning |
|-------|---------|
| `Active` | The line is still expected to recur |
| `Ended` | The line stopped recurring; its last occurrence date is shown (FR-021) |
| `Bounded` | The line is a finite arrangement with a stated occurrence count and end date (FR-011) |

A line is reported as `Ended` only when the period after its last occurrence is covered by an upload. Where the history does not cover that period, the app states that it cannot tell whether the line continued.

### DetectedSuggestion

One detected recurring line, as presented to the user.

| Field | Type | Rules |
|-------|------|-------|
| `Direction` | `RecurringDirection` | Incoming or outgoing |
| `Label` | `string` | Counterparty or source description as the user should see it |
| `Cadence` | `RecurrenceCadence` | The detected cycle. `Irregular` when no cycle is supported |
| `CadenceDetail` | `string?` | Human wording for the cadence, for example "every 2 weeks" |
| `AmountBehaviour` | `RecurringAmountBehaviour` | Fixed or variable |
| `FixedAmount` | `decimal?` | The observed amount when `AmountBehaviour` is `Fixed` |
| `TypicalAmount` | `decimal?` | The median when `AmountBehaviour` is `Variable`. Always labelled an estimate (FR-062) |
| `AmountSpreadLow` | `decimal?` | Lower bound of the observed spread |
| `AmountSpreadHigh` | `decimal?` | Upper bound of the observed spread |
| `OccurrenceCount` | `int` | Occurrences in the line |
| `FirstOccurrenceDate` | `DateOnly` | Earliest occurrence |
| `LastOccurrenceDate` | `DateOnly` | Latest occurrence |
| `OccurrenceDates` | `IReadOnlyList<DateOnly>` | The dates it occurred, for the user to judge irregularity |
| `HistoryWindow` | `DetectedHistoryWindow` | The window the line was derived from |
| `CoverageGaps` | `IReadOnlyList<CoverageGap>` | Gaps within that window |
| `Lifecycle` | `RecurringLifecycle` | Active, ended or bounded |
| `AmountChanged` | `bool` | True where the amount changed partway through the history (FR-020) |
| `BoundedArrangement` | `BoundedArrangementDetail?` | Present only for a `Bounded` cadence |
| `EvidenceStrength` | `EvidenceStrength` | `Sufficient`, `Limited` or `Insufficient` |
| `Origin` | `SuggestionOrigin` | `Detected` or `UserIdentified` |

**Rules**:

- `Origin` distinguishes an automatically detected suggestion from a line the user identified by hand (FR-034). A user-identified line is never presented as an automatically detected suggestion (FR-057).
- Every suggestion states its history window and any coverage gap (FR-015).
- A suggestion carries no category, pot, tag, confirmed flag or rejected flag (FR-024, FR-027).
- Where `AmountBehaviour` is `Variable`, `TypicalAmount` is the median of the amounts in the measurement window and the spread is the interquartile range over the same window, falling back to the line's own window when the measurement window holds no occurrence (FR-008, R4, R5 in [research.md](./research.md)).

### DetectedHistoryWindow

| Field | Type | Rules |
|-------|------|-------|
| `Start` | `DateOnly` | First day of the window |
| `End` | `DateOnly` | Last day of the window |
| `MonthsCovered` | `int` | Number of calendar months the window spans |
| `IsStandardWindow` | `bool` | True when this is the most recent three months; false for a line derived from older history (FR-069) |
| `RelativeDescription` | `string` | For example "the last 3 months" (FR-054) |
| `MeasurementWindowUsed` | `bool` | True when the typical amount and spread were measured over the most recent three months; false when they fell back to this window |

A user-identified line with no window is displayed as having **no history window** (FR-040).

### CoverageGap

| Field | Type | Rules |
|-------|------|-------|
| `Kind` | `CoverageGapKind` | `MissingHistory` or `MissedOccurrence` |
| `Start` | `DateOnly` | First day of the gap |
| `End` | `DateOnly` | Last day of the gap |
| `Description` | `string` | Relative wording by default (FR-054) |

**Rules**:

- `MissingHistory` is a period the imported statements did not cover. The app tells the user that importing more history would help (FR-050).
- `MissedOccurrence` is a period inside covered history in which the line did not occur. The app tells the user to check the account for a missed payment (FR-050).
- The two kinds are reported separately and each gap states which kind it is (FR-049, FR-050).

### BoundedArrangementDetail

| Field | Type | Rules |
|-------|------|-------|
| `Amount` | `decimal` | The amount charged per instalment |
| `IntervalDays` | `int` | The interval between instalments |
| `OccurrenceCount` | `int` | How many occurrences were observed |
| `StartDate` | `DateOnly` | First instalment |
| `EndDate` | `DateOnly` | Last instalment |
| `ProviderKeyword` | `string?` | The recognised keyword that marked the arrangement, when one did |
| `DetectionRoute` | `BoundedDetectionRoute` | `ProviderKeyword` or `InferredFromStoppedRun` |

The provider keyword marks the arrangement but never supplies the amount, interval, occurrence count or period; all four come from the observed transactions (FR-067).

### SuggestionOrigin

| Value | Meaning |
|-------|---------|
| `Detected` | Found automatically from the imported transactions |
| `UserIdentified` | Recorded by the user; not detected |

### EvidenceStrength

| Value | Meaning |
|-------|---------|
| `Sufficient` | The history supports the line; the app may present a reliable set of recurring lines |
| `Limited` | The history is shorter than three months; confidence is reduced (FR-014) |
| `Insufficient` | A single occurrence; no recurrence is asserted and no future expectation is attached (FR-017) |

## Detection input

The detector takes an immutable snapshot, so a run cannot be affected by concurrent changes.

### DetectionTransaction

| Field | Type | Rules |
|-------|------|-------|
| `Date` | `DateOnly` | Plain calendar date, no timezone (FR-052) |
| `Amount` | `decimal` | Signed; negative is outgoing, positive is incoming |
| `Kind` | `TransactionKind` | Reused from `Potsure.Budgeting` |
| `Name` | `string` | Payee or name |
| `Description` | `string?` | Memo, where the statement supplied one |
| `UploadBatchId` | `Guid` | Used to tell a cross-upload duplicate from two real same-day charges (FR-019) |

### DetectionRequest

| Field | Type | Rules |
|-------|------|-------|
| `Transactions` | `IReadOnlyList<DetectionTransaction>` | The imported transactions considered for this run |
| `StatementCoverage` | `IReadOnlyList<DateRange>` | The date range each upload covered, merged into covered intervals |
| `AsOfDate` | `DateOnly` | Today, from an injected `TimeProvider` |
| `ProviderKeywords` | `IReadOnlyList<string>` | The configured provider keyword list (FR-066) |
| `MeasurementWindowMonths` | `int` | Default 3. The window the typical amount and spread are measured over (FR-008) |

### DetectionResult

| Field | Type | Rules |
|-------|------|-------|
| `Suggestions` | `IReadOnlyList<DetectedSuggestion>` | The lines found, ordered for display |
| `UnmatchedTransactions` | `IReadOnlyList<DetectionTransaction>` | Transactions the detector could not place in a line; they stay visible to the user (FR-016) |
| `CoveredMonths` | `IReadOnlyList<DateOnly>` | The calendar months the uploads covered |
| `MissingHistoryPeriods` | `IReadOnlyList<DateRange>` | Months with no coverage |
| `HasReliableHistory` | `bool` | True when at least three months of history are covered (FR-013) |
| `StandardWindow` | `DetectedHistoryWindow` | The most recent three months |
| `RunSummary` | `DetectionRunSummary` | Counts and timing for the run record (FR-042) |

### DetectionRunSummary

| Field | Type | Rules |
|-------|------|-------|
| `TransactionsConsidered` | `int` | Candidate transactions examined |
| `CandidateGroupsFormed` | `int` | Groups the detector formed |
| `LinesDetected` | `int` | Lines detected |
| `ElapsedMilliseconds` | `long` | Elapsed time |
| `WindowStart` | `DateOnly` | The history window examined |
| `WindowEnd` | `DateOnly` | The history window examined |

The summary and a record per detected line are emitted as structured log records. They carry counts, amounts, dates and the labels the user already sees, and never raw statement content, account numbers or other secrets (FR-042 to FR-045).

## Presentation read model

The Web layer reads a flat projection of the suggestions so the page does not need to know the domain's grouping rules.

### RecurringSuggestionView

| Field | Type | Purpose |
|-------|------|---------|
| `Direction` | `RecurringDirection` | Drives the direction label and text |
| `DirectionLabel` | `string` | "Money in" or "Money out", so direction never depends on colour alone |
| `Label` | `string` | Counterparty or source |
| `CadenceLabel` | `string` | Human wording for the cadence |
| `AmountSummary` | `string` | The amount line, already labelled an estimate where the amount varies |
| `HistoryWindowLabel` | `string` | Relative wording for the window |
| `ExactDates` | `IReadOnlyList<string>` | The exact dates behind the relative wording, available on demand (FR-054) |
| `GapLabels` | `IReadOnlyList<string>` | One line per gap, naming the gap kind |
| `UnconfirmedNotice` | `string` | The statement that the line is an unconfirmed suggestion awaiting a decision (FR-030) |
| `OriginLabel` | `string` | "Detected from your statements" or "Identified by you" (FR-034) |
| `TitleId` | `string` | The element id of the row's heading, used by the row's `aria-labelledby` |
| `BoundedDetail` | `string?` | The bounded arrangement's amount, interval, occurrence count and period (FR-010) |

## Legacy alignment

The new detection types are **additive**. No legacy type is deleted, renamed or changed by this
slice, because the legacy engine is still the live path to the confirmed plan that the reporting
pages read. See the "Reporting regression" section in [plan.md](./plan.md) for the accepted
consequence of removing the legacy review page.

| Legacy type | Treatment |
|-------------|-----------|
| `RecurrenceTransactionInput`, `DetectedRecurrencePattern`, `DetectedAmountBehaviour`, `RecurrenceDetector` | **Retained unchanged.** The new detection input and `DetectedSuggestion` are separate types in a separate namespace; the legacy detector's weekly/fortnightly/monthly-only behaviour, label-only grouping and three-occurrence floor do not satisfy the 002 spec, but the legacy detector is still called by `RecurrenceReviewService` on the confirmed-plan path |
| `IncomeCadence`, `ExpenseCadence` (in `Potsure.Budgeting`) | **Retained.** The detection path uses a single new `RecurrenceCadence`. The legacy enums stay because they are typed onto the persisted `IncomeSourceEntity` and `RecurringExpenseEntity` rows and are read by `Potsure.Reporting` and the export pipeline. Detection does not write them |
| `PatternConfirmationState` | **Retained.** Not used by detection. This slice has no confirmed or rejected state (FR-024); the enum survives on the E3-R2 confirmed-plan path |
| `VariableExpenseEstimator` | **Retained.** Not used by the new detection path. Its "average monthly total" figure is a different quantity from the typical amount and spread the spec asks for, and the wording is barred from detection output (FR-062). It has two live callers (`RecurrenceReviewService`, `ExpensePatternService`) on the confirmed-plan path |
| `IncomeSourceEntity`, `RecurringExpenseEntity` | **Retained and still read.** Not written by detection. Detection assigns no category, pot or tag (FR-027); those entities belong to E3-R2 |
| `RecurrenceReviewService`, `IncomePatternService`, `ExpensePatternService`, `PatternMergeSplitService` | **Retained and still registered.** The legacy review, confirm, merge and split behaviour is no longer reachable from the UI, because the legacy review page is removed. The services survive as E3-R2 infrastructure and as the engine behind `RecurringSummaryQuery` and the reporting pages |
