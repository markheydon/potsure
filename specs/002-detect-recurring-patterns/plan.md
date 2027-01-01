# Implementation Plan: Detect recurring patterns

**Branch**: `002-detect-recurring-patterns` | **Date**: 2027-01-01 | **Spec**: [spec.md](./spec.md)

**Note**: This template is filled in by the `/speckit-plan` command; its definition describes the execution workflow.

## Summary

Deliver **detection only** for slice E3-R1: infer recurring income and recurring expense lines from imported Monzo transactions, present each as an **unconfirmed suggestion** with its direction, counterparty or source, cadence, fixed-versus-variable amount behaviour, the history window it was derived from and any coverage gaps, and let the user record a line by hand when the imported history is too short to detect reliably.

The approach **supersedes** the legacy detection path. The legacy `Potsure.Recurrence` detector groups by normalised label only, understands weekly/fortnightly/monthly only, treats income and expense as separate enumerations (`IncomeCadence`/`ExpenseCadence`), needs three occurrences before saying anything, and silently drops anything it cannot fit. The 002 spec requires the opposite: one symmetric algorithm for both directions, a grouping key of **direction + counterparty/source + amount + detected cycle**, eight cadence outcomes (daily, weekly, fortnightly, monthly, quarterly, annually, irregular, bounded arrangement), two independent classification axes (recurrence versus fixed/variable amount), coverage-gap reporting split into *missing history period* versus *missed occurrence*, and explicit honesty about what the evidence cannot support.

The new detector is **additive, not a rewrite**: the legacy detector, estimator, models and pattern services are retained unchanged because they are still the live engine behind the confirmed plan that the reporting pages read. Only the legacy *review page* is removed, because it mixed E3-R2 confirm, merge, split and category-assign behaviour into this slice. The accepted consequence is that the confirmed plan cannot be populated until E3-R2 ships, which leaves the recurring summary and the FR-20 shortfall warnings empty in the meantime. See "Reporting regression" below.

Design decisions taken in this plan (details and rationale in [research.md](./research.md)):

- **Detection is a pure, deterministic function** in `Potsure.Recurrence` over an immutable snapshot of imported transactions. It is re-run on demand; it never writes a confirmed plan, never mutates imported transactions (FR-028) and never invents a live balance (FR-029).
- **Suggestion state is not persisted as "confirmed/rejected"**. This slice has no confirmed state at all (FR-024, FR-030). A single `DetectedSuggestion` read model is produced per run, and user-identified lines are held separately as `UserIdentifiedLine` records so a re-run never disturbs them (FR-046, FR-047).
- **The three-month window is a measurement window, not an exclusion filter.** Detection scans all imported history (FR-068); the most recent three months determine the typical amount and spread (FR-008, FR-058) and anchor the "standard window" claim (FR-013), while a line found only in older history is still presented with its own stated window (FR-069).
- **Bounded arrangements are detected by two routes with keyword precedence** (FR-065): a configurable provider-keyword list matched by containment (FR-066), and inference from a regular fixed-amount run that stops (FR-066 fallback). The keyword never supplies the amount, interval, count or period; those come from observed transactions (FR-067).
- **Detection runs on demand from the UI**, not automatically on import. The spec requires detection to complete without the user ever entering, picking or confirming a date (FR-053), and a re-run to replace the previous list (FR-046). A "Run detection" action satisfies this and keeps the slice free of E3-R2 semantics.
- **The new detector is additive and the legacy engine is retained.** `Potsure.Recurrence/Detection/` is a new namespace with new types. The legacy `RecurrenceDetector` stays because `RecurrenceReviewService` calls it and feeds `RecurrenceSummaryQuery` and the reporting pages. The cost is a deliberate, recorded capability gap, not a regression: with the review page gone, no confirmed recurring line can be created until E3-R2, so the recurring summary and the FR-20 shortfall warnings stay empty. See "Reporting regression".
- **The suggestion list is a semantic list of articles, verified against the installed BlazorBlueprint package.** Five constraints came out of that verification and shape the markup: `BbCollapsible` is not used for the on-demand exact dates because it exposes no dedicated parameter for `aria-controls` or a panel `id` and hard-codes `role="region"` on every panel, and `BbAccordion` fails the same `role="region"` test even though it does supply those attributes; the `<li>` is not named, because the ARIA role table marks `listitem` as "Do Not Name"; `BbFormFieldSelect` replaces raw `BbSelect` in the manual form, because it supplies the label, helper text, error text and `aria-invalid` wiring without manual id plumbing, and `BbSelect` has no `TriggerId` parameter of its own; the run status is announced through a live region that is present in the initial markup and empty, because a region inserted already populated is silent; and every `bb:` utility in the markup was checked against the shipped stylesheet, because `bb:gap-x-3` and `bb:gap-y-1` are not shipped and would have rendered with no gap at all. See [contracts/recurring-suggestion-view.md](./contracts/recurring-suggestion-view.md).

## Technical Context

**Language/Version**: C# / .NET 10.0 (SDK pinned in `global.json`)

**Primary Dependencies**: Blazor Web App (`Potsure.Web`), BlazorBlueprint (`Bb*`) UI kit, existing `Potsure.Statements` / `Potsure.Budgeting` domain libraries, Aspire AppHost (`Potsure.AppHost`) for hosted mode, OpenTelemetry logging via `Potsure.ServiceDefaults`. **No new NuGet packages** (AGENTS.md: package changes require explicit instruction).

**Storage**: Per-owner encrypted user-state document (`UserStateDocument` in `Potsure.Data`, accessed through `PotsureUserStateContext`). Durable additions for this slice: a `UserIdentifiedLine` collection only. Detected suggestions are **not** persisted (FR-046, FR-048: each run replaces the previous list, no earlier run is retained). Imported transactions remain the sole source of detection evidence (FR-045).

**Testing**: xUnit v3 + Microsoft.Testing.Platform; `Potsure.Recurrence.Tests` for the detection algorithm (pure, no I/O); `Potsure.Infrastructure.Tests` for the orchestration and document-store round trip; `Potsure.Web.Tests` Playwright (C#) E2E for the suggestion-list journey (constitution II); NSubstitute where mocks are needed; built-in `Assert` only.

**Target Platform**: ASP.NET Core web host via Aspire; local-only mode preserved (constitution IV); responsive web on phone, tablet and desktop.

**Performance Goals**: Detection over 10,000 imported transactions completes within 60 seconds on a typical self-hosted laptop (SC-012), and the suggestion list stays navigable. Target: well under 10 seconds, achieved by single-pass bucketing with no quadratic pairwise comparison.

**Constraints**: Single Monzo account, GBP only, no currency conversion; statement dates are plain calendar dates with **no timezone** applied to month boundaries (FR-052); detection must never require a user-supplied date (FR-053); detection is read-only against imported transactions (FR-028); no raw statement content, account numbers or secrets in logs or detection records (FR-044, FR-045); UK English; no em dash in prose.

**Scale/Scope**: One user per document store; typical history of 3 to 36 months; a handful to a few hundred suggested lines; bounded arrangements modelled as a first-class cadence rather than a one-off.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Requirement | Plan compliance |
|-----------|-------------|-----------------|
| I. Code Quality | Single consistent C# style; DI for public APIs; async with `CancellationToken`; nullable honoured; warnings as errors; `dotnet format` clean | Detection is a pure static domain API in `Potsure.Recurrence` (no I/O, no DI needed); the orchestration service that reads transactions is injected via DI and propagates `CancellationToken`; nullable reference types stay enabled; new public types carry XML docs |
| II. Testing | Budgeting core unit tested with independently stated expectations; golden-file parsing tests; key user journeys have Playwright (C#) E2E; xUnit v3 + MTP + NSubstitute + built-in asserts only | Detection algorithm gets unit tests in `Potsure.Recurrence.Tests` with expectations derived from seeded statement fixtures (not snapshots of the implementation); orchestration covered in `Potsure.Infrastructure.Tests`; the suggestion-list journey gets a Playwright E2E in `Potsure.Web.Tests`; no new test packages |
| III. Maintainability | Clear module boundaries: parsing `Potsure.Statements`, **recurrence detection `Potsure.Recurrence`**, budgeting `Potsure.Budgeting`, reporting `Potsure.Reporting`; budgeting core pure; orchestration in `Potsure.Infrastructure`; web host `Potsure.Web`; small documented seams | Detection logic lives in `Potsure.Recurrence` and stays I/O-free; orchestration in `Potsure.Infrastructure/Features/Recurrence/`; UI in `Potsure.Web/Features/Recurrence/`. The domain contract specifies a **static** `RecurrenceDetection.Detect(DetectionRequest)` entry point; the seams are therefore `IUserIdentifiedLineStore` (user-identified lines) and `IDetectionRunLogger` (structured run records), both resolved through DI. `Potsure.Budgeting` **is** touched: the shared `RecurrenceCadence` enum is introduced there, because `Potsure.Recurrence` already references `Potsure.Budgeting` for `TransactionKind` and that reference must stay (the detector distinguishes income from expense by transaction kind). No new project, no new project reference |
| IV. Security & Privacy | Untrusted input validated; financial data encrypted at rest; authentication for hosted instances; account-free local-only mode; no raw statement content in logs; minimum data; complete deletion | Detection reads only already-imported, already-validated transactions; user-identified lines are stored in the existing encrypted per-owner document; hosted mode already enforces authentication; local-only mode untouched; detection records carry counts, amounts, dates and user-facing labels only (FR-044). The new collection sits inside the same encrypted document as the rest of the financial data, so the existing whole-document deletion path covers it **by construction**. `UserDataDeletionTests` verifies whole-blob deletion and would pass identically with or without the new collection, so it is **not** evidence for per-collection coverage; `PotsureUserStateContext.ClearAllFinancialData()` is updated to clear the new set, and a new focused test in `Potsure.Infrastructure.Tests` seeds a user-identified line, deletes, and asserts the collection is empty |
| V. Documentation | XML docs on public APIs and types; architecture and contributor docs under `docs/`; ADRs for significant decisions; UK English; no em dash | XML docs on every new public type and member; a new ADR records the detection model and the supersession of the legacy detector on the detection path, together with the retention of the legacy engine on the confirmed-plan path; plan, research, data model, contracts and quickstart under `specs/002-detect-recurring-patterns/` |
| VI. Transparency | Public repo with readable history; decisions traceable to specs, ADRs and constitution | Slice is traceable to `specs/discover-categorise/roadmap.md` E3-R1 and product specification FR-6 to FR-8; ADR added for the detection-model change; legacy removal is explicit in the gap table below |
| Product: Budget model | Exactly three categories, two presets; pots map to one category; no custom ratios | Detection assigns **no** category, pot or tag (FR-027). Category assignment is E3-R2. The legacy review page, which required a category to save, is removed and replaced by the suggestion page. The legacy **detector** is not removed: it is the live engine behind `RecurrenceReviewService` -> `RecurringSummaryQuery` -> the reporting pages, so it survives until E3-R2. See "Reporting regression" below |
| Product: Banking scope | One Monzo account; Monzo CSV only | Unchanged. Detection consumes imported transactions only and never parses statements |
| Aspire | Integrated resources consumed through integration packages and DI; no guessed connection strings | No new AppHost resource is needed. Detection is in-process pure logic; the only Aspire-relevant surface is the existing OpenTelemetry/logging pipeline that carries the FR-042/FR-043 detection records. No connection strings are constructed |
| Centre package management | Versions only in `Directory.Packages.props`; additions require explicit approval | **No package additions.** Detection uses only the BCL and existing project references |

**Gate result**: PASS. No constitution violation requires justification, so the Complexity Tracking table stays empty.

**Post-design re-check**: PASS, recorded in full in [research.md](./research.md) under "Constitution re-check after Phase 1 design". The design adds no project, no package and no persisted confirmed state. The one durable addition is a `UserIdentifiedLine` collection inside the existing encrypted per-owner document, which raises the document schema version from 3 to 4 and requires a new `ApplyVersion3To4` migration step. Detection records carry counts, amounts, dates and the labels the user already sees, and never raw statement content. The legacy detector, estimator, models, pattern services and `PatternConfirmationState` enum are **retained** on the confirmed-plan path, which the reporting pages still read; the accepted consequence of that is recorded in "Reporting regression" below. The Complexity Tracking table remains empty.

**Design artefacts**: [research.md](./research.md) (Phase 0 decisions), [data-model.md](./data-model.md) (Phase 1 entities), [contracts/recurrence-detection.md](./contracts/recurrence-detection.md) (domain contract), [contracts/recurring-suggestion-view.md](./contracts/recurring-suggestion-view.md) (UI contract), [quickstart.md](./quickstart.md) (validation guide).

## Reporting regression

This slice removes the legacy review page, which is the **only** producer of confirmed recurring
state in the application today. This section records the consequence explicitly so that it is a
known, accepted outcome of E3-R1 rather than a defect discovered later.

### What is removed

`DetectionReview.razor` (route `/recurrence/review`) is the only surface that writes
`PatternConfirmationState.Confirmed`. The entities are created solely through user action on that
page: `IncomePatternService.SaveAsync` and `ExpensePatternService.SaveAsync` are called from
`PatternMergeSplitService` and from the page's own code-behind, never from the import pipeline.
Removing the page therefore removes the only route to a confirmed line.

### What consequently goes quiet

The reporting chain reads confirmed rows and nothing else:

| Consumer | Reads | Effect while E3-R2 is unshipped |
|----------|-------|--------------------------------|
| `PeriodReportService.LoadConfirmedExpenseCommitmentsAsync` | `RecurringExpenses` where `State == Confirmed` | No confirmed recurring expenses enter the period projection |
| `PeriodReportService.LoadConfirmedIncomeSchedulesAsync` | `IncomeSources` where `State == Confirmed` | No confirmed recurring income enters the period projection |
| `RunwayReportService` | same two confirmed queries | Runway and shortfall warnings lose their recurring commitments |
| `TransactionAttributionService` | same two confirmed queries | Transactions are no longer attributed to a recurring expense or income source |
| `RecurringSummaryQuery` | confirmed rows plus `Suggested` rows | The recurring summary shows no confirmed rows |

The product specification lists the recurring summary as a **Must** (section 9.4) and FR-20 requires
shortfall alerts to "include confirmed fixed commitments and estimates of confirmed recurring
variable spending". Those capabilities are implemented in the code today but are driven entirely by
confirmed data. E3-R1 delivers the detection that will feed them; it does not deliver the
confirmation step that fills them.

### Why this is accepted for E3-R1

The slice boundary is deliberate and is stated in the spec itself: FR-024 forbids a confirmed or
rejected state in this slice, and the slice's stated scope excludes "all budgeting, forecast and
reporting outputs (epics E4 and E5)". The roadmap places confirmation in **E3-R2** ("Confirm and
assign"), which is still `planned`, and places the recurring summary in **E5-R5**, which depends on
E3.

The accepted cost is that between the E3-R1 release and the E3-R2 release, a user cannot populate
the confirmed plan, and the reporting pages that consume it show no recurring commitments. This is
a gap in delivered capability, not a silent breakage: the reporting code keeps compiling and
running, it simply has no confirmed rows to read.

### What is deliberately preserved

The legacy detection engine and the confirmed-plan read path **survive** this slice so that E3-R2
can build on them and so the reporting pages keep compiling and returning well-formed empty results:

| Component | Status in E3-R1 | Reason |
|-----------|------------------|--------|
| `Potsure.Recurrence/RecurrenceDetector.cs` | **Retained** | Called by `RecurrenceReviewService`, which feeds `RecurringSummaryQuery` and the reporting pages. Removing it breaks the chain |
| `Potsure.Recurrence/VariableExpenseEstimator.cs` | **Retained** | Called by `RecurrenceReviewService` and by `ExpensePatternService`. Its "average monthly total" wording is barred from *detection output* (FR-062), not from the legacy path |
| `Potsure.Recurrence/RecurrenceModels.cs` | **Retained** | Defines `DetectedAmountBehaviour`, used by `RecurrenceReviewItemExtensions` and the legacy services |
| `PatternLabelNormalizer` | **Retained** | Used by the legacy services and by `TransactionAttributionService` |
| `Potsure.Budgeting` enums (`IncomeCadence`, `ExpenseCadence`, `PatternConfirmationState`) | **Retained** | Typed onto the persisted `IncomeSourceEntity` and `RecurringExpenseEntity` rows, and used by `Potsure.Reporting` and the export pipeline. Only the *new detection path* stops using them |
| `IncomePatternService`, `ExpensePatternService`, `PatternMergeSplitService`, `RecurrenceReviewService` | **Retained** | E3-R2 infrastructure. They are not used by the new suggestion page, but they are not deleted |
| `IncomeSourceEntity`, `RecurringExpenseEntity` | **Retained** | Still read by reporting; still written by the E3-R2 path |

The new detection path is **additive**: `Potsure.Recurrence/Detection/` is a new namespace with new
types (`DetectionRequest`, `DetectionResult`, `DetectedSuggestion`, `RecurrenceCadence`) and does not
modify the legacy detector's behaviour. The shared `RecurrenceCadence` enum is introduced alongside
the legacy `IncomeCadence`/`ExpenseCadence` rather than replacing them, precisely so the legacy
persisted rows and the reporting projections stay intact.

### Inbound links to the removed route

Removing `/recurrence/review` without updating these produces broken navigation. Every one is
updated in this slice:

| File | Line | Reference |
|------|------|-----------|
| `src/Potsure.Web/Components/Layout/AppSidebar.razor` | 57 | Sidebar nav item `Recurring` |
| `src/Potsure.Web/Components/Pages/Home.razor` | 61 | Dashboard card `Recurring` |
| `src/Potsure.Web/Features/Recurrence/Pages/RecurringSummary.razor` | 71 | Income table `Review` link |
| `src/Potsure.Web/Features/Recurrence/Pages/RecurringSummary.razor` | 177 | Expense table `Review` link |
| `src/Potsure.Web/Features/Recurrence/Pages/RecurringSummary.razor` | 316 | `Review suggestions` link |

`RecurringSummary.razor` itself is **not** removed. It is the E3-R2 confirmed-state UI, and it
keeps serving the reporting pages' link to the recurring summary. Its links are repointed at the
new suggestion page.

## Project Structure

### Documentation (this feature)

```text
specs/002-detect-recurring-patterns/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   ├── recurrence-detection.md      # domain contract: detection input/output, cadence, gap kinds
│   └── recurring-suggestion-view.md # UI contract: suggestion list, manual line form, accessibility
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/
├── Potsure.Recurrence/              # Pure detection domain (no I/O)
│   ├── Detection/                   # NEW: detector, cadence inference, grouping, bounded arrangements
│   │   ├── RecurrenceDetection.cs        # NEW static entry point: Detect(DetectionRequest) -> DetectionResult
│   │   ├── CadenceInference.cs          # interval + calendar-month anchoring
│   │   ├── LineGrouping.cs              # grouping key: direction + counterparty + amount + cycle
│   │   ├── AmountClassification.cs      # fixed vs variable, typical amount, spread
│   │   ├── BoundedArrangementDetector.cs# provider keyword + run-that-stops inference
│   │   ├── HistoryWindow.cs             # window derivation, coverage gap kinds
│   │   └── DetectionOptions.cs          # thresholds, provider keyword list (configurable)
│   ├── Models/                      # NEW: DetectedSuggestion, RecurringLine, Occurrence, Cadence
│   ├── RecurrenceDetector.cs        # LEGACY RETAINED: still called by RecurrenceReviewService
│   ├── RecurrenceModels.cs          # LEGACY RETAINED: DetectedAmountBehaviour, legacy enums
│   ├── VariableExpenseEstimator.cs  # LEGACY RETAINED: two live callers
│   └── PatternLabelNormalizer.cs    # LEGACY RETAINED: used by the legacy services and attribution
├── Potsure.Budgeting/
│   └── DomainTypes.cs               # NEW shared RecurrenceCadence enum alongside the retained legacy
│                                    # IncomeCadence/ExpenseCadence/PatternConfirmationState
├── Potsure.Data/
│   ├── Entities/PotsureEntities.cs  # NEW: UserIdentifiedLine entity; legacy IncomeSource/RecurringExpense
│   │                                # entities retained and still read by reporting
│   └── Documents/UserStateDocument.cs  # NEW UserIdentifiedLines collection; CurrentSchemaVersion 3 -> 4
├── Potsure.Infrastructure/
│   ├── Features/Recurrence/         # Orchestration (folder already exists; 6 legacy files remain)
│   │   ├── RecurrenceDetectionService.cs     # NEW: loads transactions, runs detection, builds the read model
│   │   ├── UserIdentifiedLineService.cs      # NEW: record / correct / list user-identified lines
│   │   └── DetectionRunLogger.cs             # NEW: FR-042/FR-043 structured summary and per-line records
│   ├── Persistence/
│   │   ├── DocumentSchemaMigrator.cs         # TOUCH: add ApplyVersion3To4 and the "< 4" guard
│   │   └── PotsureUserStateContext.cs        # TOUCH: new DocumentSet<UserIdentifiedLineEntity> and
│   │                                         # ClearAllFinancialData() clears the new collection
│   ├── Features/Export/ExportSnapshotBuilder.cs  # TOUCH: decide whether user-identified lines are exported
│   └── DependencyInjection.cs                # TOUCH: register the new orchestration services
├── Potsure.Web/
│   ├── Features/Recurrence/Pages/
│   │   ├── RecurringSuggestions.razor(.cs)   # NEW page: /recurrence/suggestions
│   │   ├── ManualRecurringLineForm.razor(.cs)# NEW: record or correct a user-identified line
│   │   ├── DetectionReview.razor(.cs)        # LEGACY REMOVED: replaced by RecurringSuggestions
│   │   └── RecurringSummary.razor(.cs)       # RETAINED (E3-R2 confirmed-state UI); its three
│   │                                         # /recurrence/review links are repointed
│   ├── Components/Layout/AppSidebar.razor    # TOUCH: nav target -> /recurrence/suggestions
│   ├── Components/Pages/Home.razor           # TOUCH: dashboard card target -> /recurrence/suggestions
│   └── App.razor                             # lang="en" -> lang="en-GB" for British date cues
│
tests/
├── Potsure.Recurrence.Tests/        # NEW detection algorithm unit tests (pure)
│                                     # RecurrenceDetectionTests.cs REWRITTEN: it currently asserts the
│                                     # legacy detector API, which is retained but no longer the subject
├── Potsure.Infrastructure.Tests/    # Orchestration, user-identified line persistence, observability
│                                     # NEW: seeded-line deletion test (UserDataDeletionTests alone is
│                                     # whole-blob only and proves nothing per collection)
└── Potsure.Web.Tests/              # Playwright E2E for the suggestion-list journey
```

**Structure Decision**: Keep the existing bounded-context layout (CONVENTIONS.md, ADR-0002). Detection logic is a new `Detection/` folder inside `Potsure.Recurrence` because the context has outgrown four flat files. The new folder is **additive**: the legacy `RecurrenceDetector.cs`, `RecurrenceModels.cs`, `VariableExpenseEstimator.cs` and `PatternLabelNormalizer.cs` are all retained, because `RecurrenceReviewService` still calls the legacy detector and the estimator, and `RecurrenceReviewService` feeds `RecurringSummaryQuery` and the reporting pages (see "Reporting regression"). Orchestration follows the ADR-0002 rule that Infrastructure and Web use paired `Features/Recurrence/` folders; that folder already exists and the three new orchestration files sit alongside its six legacy files. The UI adds a dedicated `/recurrence/suggestions` route and removes the legacy `/recurrence/review` route, which mixed E3-R2 confirm/merge/split/category-assign behaviour into the E3-R1 slice. No new project, no new package, no new project reference.

### Legacy alignment gap summary

Existing implementation is treated as **legacy** and is superseded by the 002 spec **for the
detection path**. Where a legacy component is still on the live path to another feature, it is
**retained** rather than replaced; see "Reporting regression" above and the retained rows below.

| Spec area | Current state (branch) | Target per 002 spec |
|-----------|------------------------|-----------------------|
| Cadence coverage | `RecurrenceDetector` supports weekly, fortnightly, monthly only | daily, weekly, fortnightly, monthly, quarterly, annually, irregular, bounded arrangement (FR-005, FR-010) |
| Income vs expense symmetry | Split `IncomeCadence`/`ExpenseCadence` enums, split `IncomePatternService`/`ExpensePatternService`; mixed-direction groups dropped | One algorithm for both directions, distinguished only by direction (FR-001, FR-002) |
| Grouping key | Normalised label only; same counterparty at two amounts merges into one line | Direction + counterparty/source + amount + detected cycle (FR-061, FR-070) |
| Income evidence | Group needs 3 occurrences; a once-seen income source is silently dropped | At least 2 receipts to propose an income source as recurring; once-seen source never proposed and never given an expectation (FR-059, SC-025) |
| Irregular income | Discarded (no cycle matched) | Presented as an irregular-cadence line with typical amount, spread and occurrence dates (FR-056, SC-022) |
| Amount classification | Single `DetectedAmountBehaviour`; variable lines get a null typical amount; no spread | Fixed vs variable independent of recurrence; typical amount plus observed spread over the most recent three months, labelled an estimate (FR-008, FR-009, FR-062) |
| Monthly drift | Day-gap median only; a 30th then a 1st reads as 2 days, so the line is lost | Calendar-month anchoring with tolerant drift (FR-051, SC-019) |
| Bounded arrangements | Not modelled at all | Bounded cadence with amount, interval, occurrence count and start/end dates; provider keyword takes precedence (FR-010, FR-065 to FR-067) |
| History window | No window, no coverage gap, no months of history | Window stated per suggestion; gaps split into missing history period versus missed occurrence (FR-015, FR-049, FR-050) |
| Confirmation state | `PatternConfirmationState.Suggested/Confirmed/Rejected` persisted and displayed | No confirmed or rejected state in this slice; every line is an unconfirmed suggestion (FR-024, FR-030) |
| Merge / split / reject | `PatternMergeSplitService` and the review page perform E3-R2 work | The **page** is removed, so the merge/split/reject actions are no longer reachable. `PatternMergeSplitService` itself is **retained and stays registered**; it is E3-R2 infrastructure and E3-R2 rebuilds on it. Only the page's use of it goes away |
| Category and pot assignment | `ExpensePatternService` requires a category to save a pattern | Detection assigns no category, pot or tag (FR-027); E3-R2 |
| Re-run behaviour | Review page merges persisted patterns with detected ones | Each run replaces the previous suggestion list; user-identified lines are untouched (FR-046, FR-047) |
| Manual identification | Not available | User records a line with cadence, amount behaviour and optional history window; correctable (FR-033 to FR-035, FR-039, FR-057) |
| Accessibility | `BbLabel` without `For` wraps `BbSelect`, so the label association silently fails; no per-line accessible name; no live region for run status | `BbFormFieldSelect` for every select; `bb:sr-only` attribute prefixes inside a named `<article>`; hand-rolled disclosure with `aria-controls` and `aria-details`; live region present in the initial markup (FR-063, FR-064) |
| Language and locale | `<html lang="en">`; dates not given an invariant unambiguous form | `lang="en-GB"`; dates rendered `d MMMM yyyy` with `CultureInfo.InvariantCulture`; amounts unsigned for outgoing lines with direction carried by text (FR-064) |
| Observability | None | Per-run summary and per-line structured record, no raw statement content (FR-042 to FR-045) |
| Document schema | `UserStateDocument.CurrentSchemaVersion` is 3; `DocumentSchemaMigrator` steps v0 to v3 | Bumped to 4 for the `UserIdentifiedLines` collection. A new `ApplyVersion3To4` step is **required**: bumping the constant alone would let existing v3 documents load as v3 and be re-saved as v4 without initialising the collection |
| Navigation to the removed route | Five inbound links point at `/recurrence/review` (sidebar, home card, three in the recurring summary) | All repointed at `/recurrence/suggestions`, so no link 404s |
| Legacy estimator | `VariableExpenseEstimator` computes an "average monthly total" for the E3-R2 confirmed-plan flow | Not used by the new detection path. Its "average monthly total" wording is barred from detection output (FR-062). It is **retained**, because it has two live callers (`RecurrenceReviewService` and `ExpensePatternService`) on the confirmed-plan path that survives until E3-R2. The new detection path replaces it with typical amount plus spread |
| Legacy detector | `RecurrenceDetector` is called by `RecurrenceReviewService`, which feeds `RecurringSummaryQuery` and the reporting pages | **Retained** unchanged on the legacy path. The new `Detection/RecurrenceDetection` is a separate, additive implementation; the two never share types |

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| (none) | | |
