# Contract: Recurrence detection domain

**Feature**: `002-detect-recurring-patterns` | **Date**: 2027-01-01

The contract between the Web layer and the pure detection domain. Every type here lives in `Potsure.Recurrence` and performs no I/O. The Web layer maps its own view models onto these types; the domain knows nothing about Blazor, persistence or logging.

## Entry point

```csharp
namespace Potsure.Recurrence;

public static class RecurrenceDetection
{
    public static DetectionResult Detect(DetectionRequest request);
}
```

`Detect` is deterministic: the same `DetectionRequest` always produces the same `DetectionResult`. It never throws for an empty transaction set; it returns an empty suggestion list with `HasReliableHistory` false.

## DetectionRequest

```csharp
public sealed record DetectionRequest
{
    public required IReadOnlyList<DetectionTransaction> Transactions { get; init; }
    public required IReadOnlyList<DateRange> StatementCoverage { get; init; }
    public required DateOnly AsOfDate { get; init; }
    public IReadOnlyList<string> ProviderKeywords { get; init; } = [];
    public int MeasurementWindowMonths { get; init; } = 3;
}
```

| Field | Contract |
|-------|----------|
| `Transactions` | The imported transactions to consider. Callers pass a snapshot, so a run is unaffected by concurrent changes |
| `StatementCoverage` | The date range each upload covered. The detector merges these into covered intervals and derives the missing-history periods from them |
| `AsOfDate` | Today. Callers take this from an injected `TimeProvider` so the three-month window is deterministic in tests |
| `ProviderKeywords` | The configured recognised provider keywords (FR-066). Matched case-insensitively by containment against the transaction description. The detector never holds a keyword list of its own |
| `MeasurementWindowMonths` | The window the typical amount and spread are measured over (FR-008). Defaults to 3 |

**Validation**: `MeasurementWindowMonths` below 1 is treated as 1. `AsOfDate` later than the newest transaction date is allowed; the measurement window then ends at the later of the two.

## DetectionTransaction

```csharp
public readonly record struct DetectionTransaction(
    DateOnly Date,
    decimal Amount,
    TransactionKind Kind,
    string Name,
    string? Description,
    Guid UploadBatchId);
```

`Amount` is signed: negative is money out, positive is money in. `Date` is a plain calendar date with no timezone (FR-052). `Description` is the statement memo, where one was supplied; it is the text the provider keyword is matched against.

## DetectionResult

```csharp
public sealed record DetectionResult
{
    public required IReadOnlyList<DetectedSuggestion> Suggestions { get; init; }
    public required IReadOnlyList<DetectionTransaction> UnmatchedTransactions { get; init; }
    public required IReadOnlyList<DateRange> MissingHistoryPeriods { get; init; }
    public required bool HasReliableHistory { get; init; }
    public required DetectedHistoryWindow StandardWindow { get; init; }
    public required DetectionRunSummary RunSummary { get; init; }
}
```

| Field | Contract |
|-------|----------|
| `Suggestions` | The detected lines, ordered incoming before outgoing, then by cadence, then by label |
| `UnmatchedTransactions` | Transactions the detector could not place in a line. They are reported so the app can keep them visible rather than silently discard them (FR-016) |
| `MissingHistoryPeriods` | Calendar months the uploads did not cover (FR-049) |
| `HasReliableHistory` | True when at least three months of history are covered (FR-013) |
| `StandardWindow` | The most recent three months, used as the reference window for the reliable-listing claim |
| `RunSummary` | Counts and timing for the run record (FR-042) |

## DetectedSuggestion

See [data-model.md](../data-model.md) for the full field list. The domain-level guarantees are:

| Guarantee | Requirement |
|-----------|-------------|
| `Direction` is exactly one of incoming or outgoing; income and expense are detected by the same algorithm | FR-001 |
| Each suggestion corresponds to one identifiable source of incoming money; income is never presented as one combined figure | FR-002, FR-003 |
| `Cadence` is inferred from occurrence spacing; no user-supplied date is ever required | FR-005, FR-053 |
| `AmountBehaviour` is derived from the amounts alone, never from the timing | FR-006, FR-009 |
| A variable-amount suggestion carries a `TypicalAmount` and a spread, measured over the measurement window | FR-008, FR-058, FR-062 |
| Two occurrences from one counterparty at different amounts are two suggestions, neither blended | FR-061 |
| Two occurrences from one counterparty at the same amount on different cycles are two suggestions | FR-070 |
| A suggestion carries no category, pot, tag, confirmed flag or rejected flag | FR-024, FR-027 |
| A single-occurrence group is never proposed as recurring and carries no future expectation | FR-017 |

## Cadence inference

```csharp
public static class CadenceInference
{
    public static RecurrenceCadence Infer(
        IReadOnlyList<DateOnly> occurrences,
        DateOnly asOfDate,
        out string detail);
}
```

The inference scores a fixed set of calendar-rule hypotheses and returns the best supported one, or `Irregular` when none qualifies.

| Hypothesis | Rule | Tolerance |
|-----------|------|-----------|
| `Daily` | One day between occurrences | 1 day |
| `Weekly` | Same weekday, 7-day step | 2 days |
| `Fortnightly` | Same weekday, 14-day step | 3 days |
| `Monthly` | Day-of-month anchor, 1-month step | 3 days of day-of-month, plus an end-of-month overflow rule |
| `BiMonthly` | Day-of-month anchor, 2-month step | 4 days |
| `SemiMonthly` | Two day-of-month anchors within a month | 3 days |
| `Quarterly` | Day-of-month anchor, 3-month step | 5 days |
| `Annually` | Day-of-month anchor, 12-month step | 10 days |

**Monthly adjacency**, between two consecutive occurrences `d1 < d2`, holds when the occurrences are one month apart and either:

- the absolute difference between their day-of-month values is at most 3; or
- `d1.Day >= 25` and `d2.Day <= 7` and the days elapsed across the boundary are at most 7.

The second branch is what makes an occurrence on 30 January followed by one on 1 February a single monthly line (FR-051, SC-019).

**Acceptance**: a hypothesis is accepted when it explains at least 80% of the occurrences and beats the runner-up by at least 10 percentage points. Ties break by specificity, most specific first: `Daily`, `Weekly`, `Fortnightly`, `Monthly`, `BiMonthly`, `SemiMonthly`, `Quarterly`, `Annually`.

**Minimum evidence**: a cycle is asserted only with three or more occurrences. With two occurrences the cycle is left unestablished rather than guessed, because a two-point series is equally consistent with weekly and with monthly.

## Amount classification

```csharp
public static class AmountClassification
{
    public static RecurringAmountBehaviour Classify(IReadOnlyList<decimal> amounts, out decimal typicalAmount, out decimal spreadLow, out decimal spreadHigh);
}
```

- **Fixed** when the spread of the amounts is within `max(50p, 1% of the median)`.
- **Variable** otherwise, with `typicalAmount` the **median** and the spread the **interquartile range**, computed by linear interpolation on the sorted amounts.

The classification reads the amounts only. A line with stable amounts and irregular dates is `Fixed` and is never reported as variable-amount (FR-009).

**Amount change**: `DetectedSuggestion.AmountChanged` is true where the amount series shows a **step** - the series splits cleanly into an earlier level and a later level - in which case the line is flagged rather than averaged (FR-020). Two amounts **interleaved** in time are two separate lines (FR-061).

## Bounded arrangements

```csharp
public static class BoundedArrangementDetector
{
    public static IReadOnlyList<BoundedArrangementDetail> Detect(
        IReadOnlyList<DetectionTransaction> transactions,
        IReadOnlyList<string> providerKeywords);
}
```

**Route 1, provider keyword**: a description containing a configured keyword marks the transaction as the start of a bounded arrangement. The keyword supplies nothing about the amount, interval, occurrence count or period; all four come from the observed transactions (FR-067). Where a keyword matches, this route takes precedence over the inference route (FR-065).

**Route 2, inferred**: a run of fixed-amount payments at a regular interval that stops and does not resume is a bounded arrangement.

**Separating two arrangements from one provider**: occurrences are segmented by normalised description first, then by a gap threshold of `1.5 x` the observed interval, then by partitioning into consecutive chunks of the observed occurrence count (FR-065, SC-032).

## History and coverage

```csharp
public static class HistoryWindow
{
    public static DetectedHistoryWindow Build(
        IReadOnlyList<DateRange> statementCoverage,
        DateOnly asOfDate,
        int measurementWindowMonths);

    public static IReadOnlyList<CoverageGap> FindGaps(
        DetectedSuggestion suggestion,
        IReadOnlyList<DateRange> statementCoverage,
        DateOnly asOfDate);
}
```

**Three windows**:

| Window | Purpose |
|--------|---------|
| Recurrence | The whole imported history. Establishes that a line recurs, its cycle, its first and last occurrence and its lifecycle |
| Measurement | The most recent three months. The typical amount and the spread are measured here (FR-008, FR-058) |
| Stated | The window the line is presented as derived from |

A line with no occurrence inside the measurement window falls back to its own stated window for the typical amount and spread, and says so (FR-069).

**Gap kinds**:

| Kind | Meaning | User-facing consequence |
|------|---------|------------------------|
| `MissingHistory` | The imported statements did not cover the period | Import more history |
| `MissedOccurrence` | Covered history in which the line did not occur | Check the account for a missed payment |

A month with no coverage can never contain a missed occurrence. A missed occurrence is not reported for an expected date that has not yet passed, nor for a month whose coverage ends before the month ends (FR-049, FR-050, FR-055).

## Detection options

```csharp
public sealed record DetectionOptions
{
    public IReadOnlyList<string> ProviderKeywords { get; init; } = ["Klarna"];
    public int MeasurementWindowMonths { get; init; } = 3;
    public decimal MinimumIncomeOccurrences { get; init; } = 2;
    public int MinimumExpenseOccurrences { get; init; } = 3;
    public int MinimumCycleOccurrences { get; init; } = 3;
    public int MinimumIrregularExpenseOccurrences { get; init; } = 4;
    public int MinimumKeywordArrangementOccurrences { get; init; } = 2;
    public int MinimumInferredArrangementOccurrences { get; init; } = 3;
    public decimal FixedAmountTolerancePence { get; init; } = 50m;
    public decimal FixedAmountToleranceRatio { get; init; } = 0.01m;
    public int RefundMatchWindowDays { get; init; } = 7;
}
```

The provider keyword list is configuration held outside the detection code, so a provider can be added without changing the detection logic (FR-066).

## Error handling

The detector does not throw for bad input. It returns an empty result and reports the reason through the run summary. The only exception is a null `Transactions` or `StatementCoverage` collection, which is a programming error at the call site.

## What this contract deliberately does not cover

| Not here | Belongs to |
|----------|------------|
| Confirming, rejecting, merging or splitting a suggestion | E3-R2 |
| Assigning a budget category, a bank pot or a tag | E3-R2 |
| Remembering corrections or previous detection runs on re-upload | E3-R3 |
| One-off categorisation | E3-R4 |
| Budgeting, forecast and reporting outputs | E4, E5 |

## Relationship to the legacy detector

This contract describes a **new, additive** detection implementation in `Potsure.Recurrence/Detection/`.
The legacy `RecurrenceDetector` is **not** modified or replaced. It remains the live engine behind
`RecurrenceReviewService`, which feeds `RecurringSummaryQuery` and the reporting pages, and it is
retained until E3-R2. The two implementations share no types: this contract's `DetectionRequest`,
`DetectionResult`, `DetectedSuggestion` and `RecurrenceCadence` are distinct from the legacy
`RecurrenceTransactionInput`, `DetectedRecurrencePattern` and `DetectedAmountBehaviour`.

This contract also does not describe the removal of the legacy review page or its consequences for
the confirmed plan. Those are recorded in the "Reporting regression" section of [plan.md](../plan.md).
