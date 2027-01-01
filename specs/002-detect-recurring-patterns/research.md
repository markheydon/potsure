# Research: Detect recurring patterns

**Feature**: `002-detect-recurring-patterns` | **Date**: 2027-01-01 | **Spec**: [spec.md](./spec.md)

This document records the Phase 0 decisions for slice E3-R1. Each entry states the decision, the rationale, and the alternatives that were evaluated and rejected. Every "NEEDS CLARIFICATION" item in the plan's Technical Context is resolved here.

## R1. Cadence inference method

**Decision**: Score a fixed set of **calendar-rule hypotheses** against each candidate group, rather than clustering inter-arrival gaps or running autocorrelation.

Each hypothesis is a predicate over dates: `Daily` (gap of 1 day), `Weekly` (same day of week, step 7), `Fortnightly` (same day of week, step 14), `Monthly` (day-of-month anchor, month step 1), `Quarterly` (day-of-month anchor, month step 3), `Annually` (day-of-month anchor, month step 12), `SemiMonthly` (two day-of-month anchors within a month), `BiMonthly` (month step 2), and `Irregular` (the fallback when no hypothesis qualifies).

For each hypothesis the detector computes a **coverage score**: the proportion of observed occurrences the hypothesis explains, where an occurrence is explained when the date the hypothesis predicts for it lands within that hypothesis's tolerance. The hypothesis with the highest coverage wins, provided it clears an acceptance threshold and beats the runner-up by a margin. Ties break by specificity, most specific first:

```text
Daily > Weekly > Fortnightly > Monthly > BiMonthly > SemiMonthly > Quarterly > Annually
```

Detection classifies a line's cycle only when it has **three or more occurrences**. With two occurrences the cycle is genuinely unknowable (a two-point series is consistent with weekly and with monthly), so the line is reported with its cycle unestablished rather than guessed. This is compatible with FR-059, which sets two receipts as the floor for *proposing an income source as recurring* - the source is proposed; its cycle is simply not asserted.

**Rationale**: The spec requires a calendar-month anchor with tolerant drift (FR-051), so the monthly hypothesis must be evaluated in calendar space, not in day space. A day-gap median cannot distinguish "monthly" from "every 30 days", and fails outright on the spec's own example of an occurrence on the 30th followed by one on the 1st, where the day gap is 2. Autocorrelation and Fourier methods are statistically meaningless over the three to twelve observations that a three-month history provides, and produce unstable periods.

**Alternatives considered**:
- *Median inter-arrival gap with tolerance bands* - rejected as the classifier, retained as a cheap pre-filter and as a confidence signal. It cannot express a calendar-month anchor and merges "monthly" with "every 30 days".
- *Autocorrelation / Fourier periodogram* - rejected: meaningless at the sample sizes in scope and not explainable to a user who asks why a line is called monthly.
- *Statistical changepoint detection (PELT, WBS, ClaSP)* - rejected: unjustified overhead for three or four points per arrangement, and it over-splits single arrangements when the spacing between purchases varies.
- *One fixed gap per cadence with no hypothesis competition* - rejected: the spec's 30th-then-1st case and the same-amount-different-cycle case (FR-070) both need the detector to compare competing explanations rather than commit to the first that fits.

## R2. Calendar-month anchoring and tolerant drift

**Decision**: Evaluate the monthly hypothesis by **forward prediction from an anchor**, not by comparing consecutive gaps.

The anchor is the modal day-of-month of the group, computed over a 31-bucket histogram, with an explicit **end-of-month** anchor type when every occurrence falls on the last day of its month. For each occurrence the detector predicts the date the hypothesis implies and compares it with the observed date.

Two consecutive observations `d1 < d2` are treated as the same monthly cycle when `monthsApart == 1` and either:

- **Same slot**: the absolute difference between their day-of-month values is at most 3; or
- **End-of-month overflow**: `d1.Day >= 25`, `d2.Day <= 7`, and the elapsed days across the boundary - `(days in d1's month - d1.Day) + d2.Day` - are at most 7.

The overflow branch is what satisfies FR-051 and SC-019: an occurrence on 30 January followed by one on 1 February has an absolute day-of-month difference of 29 but an elapsed span of 2 days, and is recognised as one monthly line.

The forward-prediction form also keeps "every 30 days" from being called monthly: a 30-day series drifts off its day-of-month anchor over successive months and therefore scores below the monthly hypothesis, while a line anchored to the 15th scores highly.

**Rationale**: FR-051 and SC-019 require the 30th-then-1st case to be one monthly line, and the edge case list requires that such drift is never read as a change of cadence or as two separate lines. Calendar space is the only representation that expresses this directly.

**Alternatives considered**:
- *Circular day-of-month distance on a 31-day cycle* - rejected as the primary test: it would also unify 30 January with 29 March, which are two months apart and are not the same monthly slot.
- *Clamping the day-of-month to the length of each month* - retained as part of the expected-date computation, but insufficient alone because it cannot express the 30th-then-1st overflow.
- *Comparing consecutive gaps only* - rejected: the forward-prediction form accumulates drift information across the whole series rather than one interval at a time, which is what distinguishes a true monthly anchor from a drifting 30-day pattern.

## R3. Grouping into recurring lines

**Decision**: Group on a **two-stage key**: first by `(direction, normalised counterparty)`, then split within that group by **amount cluster** and by **cycle**.

Within a `(direction, counterparty)` group the detector clusters amounts by single-linkage over a gap threshold of `max(50p, 1% of the cluster median)`, then separates any residual that shares the same amount but follows a different cycle. A cluster whose occurrences fit one cycle cleanly becomes a line. Where the best cycle explains only part of the cluster, the unexplained occurrences are tested for their own cycle; if they fit a different cycle with three or more occurrences, the cluster is split into two lines (recursion depth capped at 3). Otherwise the unexplained occurrences are reported as **missed occurrences**, not as a new line.

The **amount-change** case is resolved before clustering by testing the amount series for a **step**: the series is split at the point that minimises the total absolute deviation from the two segment medians. If the two segment medians differ by more than the amount tolerance and the split materially improves the fit, the group stays a **single line** with a flagged amount change (FR-020). If the two amounts are **interleaved** in time, they are two separate lines (FR-061). A price change and two genuinely different commitments are therefore distinguished by their time structure rather than by an arbitrary threshold.

**Rationale**: FR-061 and SC-027 require two amounts from one counterparty to be separate lines, while FR-020 requires a mid-history price change to be flagged on one line rather than averaged. A single flat key cannot satisfy both; the step-versus-interleaved distinction can. FR-070 and SC-035 additionally require the same counterparty at the same amount on two cycles to be separate lines, which is why the cycle participates in the split.

**Alternatives considered**:
- *Flat key of `(direction, counterparty, exact amount, cycle)`* - rejected: it cannot represent a line whose amount changed mid-history, because the changed occurrences would fall into a second key and appear as an unrelated line.
- *Grouping by counterparty alone* - rejected: merges two distinct commitments to one payee into a single blended line, which FR-061 and SC-027 forbid outright.
- *Clustering by amount alone, without a counterparty* - rejected: unrelated merchants that happen to charge the same amount would merge.
- *Splitting on the day-of-month slot alone* - rejected: the same counterparty at the same amount on two cycles (FR-070) would still merge.

## R4. Amount classification as an independent axis

**Decision**: Classify amount behaviour from the amount series **only**, never from the timing. Timing regularity and amount behaviour are reported as two separate facts about a line.

A line is **fixed-amount** when the spread of its amounts falls within `max(50p, 1% of the median)`. It is **variable-amount** otherwise. A line whose amounts are stable but whose dates wander is therefore fixed-amount with irregular timing, and is never labelled variable-amount (FR-009).

For a variable-amount line the **typical amount** is the **median** of the amounts in the measurement window, and the **spread** is the **interquartile range** - the 25th to 75th percentile - computed by linear interpolation on the sorted amounts. The observed **range** (minimum to maximum) is reported alongside it as a secondary figure.

**Rationale**: FR-008, FR-056 and FR-058 require the typical amount and the spread to be measured over the most recent three months of imported history, and FR-062 requires the term "typical amount" with an estimate label. The median is robust to the occasional large outlier, and the interquartile range has a 25% breakdown point, whereas the minimum-to-maximum range is decided entirely by the two most extreme points and is meaningless at three observations.

**Alternatives considered**:
- *Mean* - rejected: one large purchase skews the figure and the spec's own wording is "typical", which the median expresses directly.
- *Trimmed mean* - rejected: a point estimate with no natural interval, unstable at small sample sizes, and harder to explain than a median.
- *Minimum-to-maximum as the primary spread* - rejected: entirely determined by the two extremes; with three observations it reports noise as if it were a pattern.
- *Mean absolute deviation* - rejected: under-reports spread when more than half the amounts are identical, which is exactly the mixed case the spec asks about.
- *Coefficient of variation as the fixed/variable test* - rejected as the primary test: unstable near zero and for small samples; retained only as an auxiliary signal.
- *Reporting the spread as "average monthly total"* - rejected outright: FR-062 bars that wording, and the legacy estimator's "average monthly total" figure is an average over calendar months, which is a different quantity from the spread of individual occurrences that the spec asks for.

## R5. The measurement window versus the recurrence window

**Decision**: Detection distinguishes three windows.

1. **Recurrence window**: the whole imported history. This establishes that a line recurs, its first and last occurrence, its cycle and whether it has ended.
2. **Measurement window**: the most recent three months of imported history. The typical amount and the spread are computed here (FR-008, FR-056, FR-058).
3. **Stated window**: the window the line is presented as having been derived from - its own first-to-last occurrence span, or its coverage-derived span.

When a line has no occurrence inside the measurement window - because it ended earlier, or because it lives only in older history - the typical amount and spread fall back to the line's own stated window, and the line states which window those figures came from. Without this fallback a line found only in older history would render with no amount at all (FR-069).

**Rationale**: FR-068 requires detection over all imported history and forbids discarding transactions because they fall outside three months, while FR-008 requires the typical amount and spread to be measured over the most recent three months. These are only compatible if the two windows are separate. FR-069 additionally requires a line found only in older history to be presented with its own window, not the standard one.

**Alternatives considered**:
- *Restrict detection to three months* - rejected: violates FR-068 and loses lines that live in older history.
- *Measure the typical amount over the whole history* - rejected: violates FR-008 and FR-058, which the 2027-01-01 clarification session settled explicitly.
- *One window for everything* - rejected: cannot satisfy both FR-008 and FR-069.

**Window endpoints**: the measurement window ends at the later of today and the most recent imported transaction date, and starts three calendar months before it. Today comes from an injected `TimeProvider` so tests are deterministic.

## R6. Coverage gaps versus missed occurrences

**Decision**: Report two distinct gap kinds, and derive both from an explicit **coverage model** rather than from transaction absence.

The coverage model is built from the date range each statement upload covered, merged into a union of covered intervals. A **missing history period** is a maximal run of calendar months with no coverage. A **missed occurrence** is an expected occurrence date for a line where the containing month **is** covered by an upload but no occurrence of the line falls within the cycle's tolerance of that date.

Two exclusions keep the report honest. A month with no coverage can never contain a missed occurrence - it is a missing history period instead. And a missed occurrence is not reported for an expected date that has not yet passed, nor for a month whose coverage ends before the month ends, because an incomplete current month is not evidence of a missed payment.

**Rationale**: FR-049 and FR-050 require the two kinds to be reported separately so the user can tell "import more history" from "check the account". Deriving both from the same coverage model is the only way to make that distinction reliably. FR-055 requires the gaps to be inferred and reported without prompting the user.

**Alternatives considered**:
- *Infer missing history from gaps between transaction dates* - rejected: a month can be fully covered and simply contain no transactions, which would be misreported as missing history.
- *Infer missed occurrences from transaction absence alone* - rejected: cannot distinguish a missed payment from an unimported month.
- *Report one combined "gap" notion* - rejected: directly contradicts FR-049 and FR-050.

## R7. Lifecycle: ended lines versus bounded arrangements

**Decision**: Report **cadence** and **lifecycle** as two separate facts rather than as one type.

- `Cadence` is one of `Daily`, `Weekly`, `Fortnightly`, `Monthly`, `BiMonthly`, `SemiMonthly`, `Quarterly`, `Annually`, `Irregular`, or `Bounded`.
- `Lifecycle` is one of `Active`, `Ended`, or `Bounded`.
- A **bounded arrangement** is `Cadence = Bounded` with `Lifecycle = Bounded`, and carries a stated occurrence count and a stated start and end date.
- A **line that stopped** keeps its own cadence - a monthly line that stopped is `Cadence = Monthly`, `Lifecycle = Ended`, with its last occurrence date shown (FR-021).
- A **line that started late** states the shorter period it actually covers (FR-022).

A line is only reported as `Ended` when the period after its last occurrence is **covered by an upload**. Where the history does not cover that period, the app states that it cannot tell whether the line continued, rather than asserting that it ended.

**Rationale**: FR-011 requires a bounded arrangement to be shown as bounded without implying continuation, FR-021 requires a stopped line to be shown as ending, and FR-010 requires a bounded arrangement to carry its interval and occurrence count. A single type cannot hold both the "ended" and the "bounded" facts without conflating them. The coverage model from R6 is what makes the "ended" claim defensible.

**Alternatives considered**:
- *A single `Cadence.Bounded` type for both* - rejected: would report an open-ended monthly line that lapsed as though it had a known finite count.
- *Treating every stopped run as bounded* - rejected: contradicts FR-021, which distinguishes a line that ceased from a bounded arrangement.
- *Asserting "ended" regardless of coverage* - rejected: overclaims on a short or patchy history, which the spec's honesty requirements forbid.

## R8. Bounded arrangement detection

**Decision**: Two routes, with the provider keyword taking precedence, exactly as FR-065 requires.

**Route 1, provider keyword**: the transaction description is tested for containment of any configured provider keyword, case-insensitively. A match marks the transaction as the start of a bounded arrangement. The keyword supplies **nothing** about the amount, interval, occurrence count or period; all four are derived from the observed transactions (FR-067). The keyword list is injected configuration, so a provider can be added without touching detection logic (FR-066). It starts with `Klarna`.

**Route 2, inferred from a run that stops**: a run of fixed-amount payments at a regular interval whose last occurrence is followed by a covered period long enough to expect another occurrence, and which does not resume, is reported as a bounded arrangement with an inferred occurrence count.

**Separating two arrangements from the same provider**: within a provider-keyword group, occurrences are segmented. The **primary** discriminator is the normalised description, because separate purchases carry different merchant references while instalments of one purchase share a descriptor. Where descriptions are identical, the **fallback** is a gap threshold of `1.5 x the observed interval` between consecutive occurrences. Where descriptions and gaps both fail to separate - two purchases at the same amount and the same spacing - the occurrences are partitioned into consecutive chunks of the observed occurrence count.

**Rationale**: FR-065 requires both routes with keyword precedence; FR-066 requires a configurable list matched by containment; FR-067 requires the parameters to come from observation; SC-031 and SC-032 require separate arrangements with no cross-contamination of amounts.

**Alternatives considered**:
- *Grouping all provider-keyword occurrences into one arrangement* - rejected: directly contradicts SC-032 and FR-065's companion edge case.
- *Hard-coding an instalment count or interval per provider* - rejected: FR-067 forbids deriving the arrangement's parameters from the keyword, and FR-010 requires the count to come from observation.
- *Using the provider keyword alone, with no inference route* - rejected: FR-065 requires the fallback for arrangements where no keyword matches.
- *Pure gap segmentation with no description discriminator* - rejected: for a provider whose instalments are charged close together, the gap between the last instalment of one purchase and the first instalment of the next can be small, so gap segmentation alone merges two purchases.

## R9. Evidence thresholds and honesty about thin evidence

**Decision**: Set minimum evidence per line type, and never assert what the evidence cannot support.

| Situation | Threshold | Behaviour |
|-----------|-----------|-----------|
| Income source proposed as recurring | 2 occurrences | At least two receipts before proposing; a once-seen source is never proposed and carries no expectation of repeating (FR-059) |
| Expense line proposed | 3 occurrences | Two same-payee charges are not a pattern |
| Cycle asserted | 3 occurrences | With two occurrences the cycle is left unestablished rather than guessed |
| Irregular expense line proposed | 4 occurrences | Three scattered charges to one payee are not a pattern; below this the transactions stay visible as unmatched rather than becoming a line (FR-016) |
| Keyword-marked bounded arrangement | 2 occurrences | Enough to establish that an arrangement exists |
| Inferred bounded arrangement | 3 occurrences | A regular run is needed before it can be called an arrangement |

A line with a single occurrence is never proposed and is never given a future expectation. Where the history is shorter than three months, the app states the period actually used, states that confidence is reduced, and says that uploading more history improves the suggestions (FR-014). Where annual or quarterly income is present that the history cannot confirm, the app says so plainly and points to multi-year history (FR-060).

**Rationale**: FR-059 and SC-025 set the income floor explicitly. The spec's honesty requirements (FR-017, FR-018, SC-009, SC-026) are about not overclaiming, so a single threshold table is easier to hold consistent than per-case reasoning scattered through the algorithm. FR-016 requires transactions the detector cannot explain to stay visible rather than be discarded.

**Alternatives considered**:
- *One threshold for every line type* - rejected: FR-059 sets two receipts for income specifically, and the spec treats a two-occurrence expense as not yet a pattern.
- *No threshold, only confidence scoring* - rejected: FR-059 and SC-025 are stated as absolutes, not as a confidence band.
- *Discarding unmatched transactions* - rejected: contradicts FR-016.

## R10. Refunds, transfers and duplicates

**Decision**: Apply exclusions and de-duplication **before** any grouping.

- **Internal transfers and pot movements** are excluded entirely (FR-036, FR-037). They are never candidate occurrences.
- **Refunds** are candidate occurrences only when they are ordinary incoming money. A refund that matches an existing charge - same counterparty, opposite direction, equal absolute amount, within seven days - **offsets** that line: it is removed from the line's occurrence set and its amount is netted off the corresponding charge (FR-038). A refund with no matching charge is treated as ordinary incoming money and may form a line of its own.
- **Duplicate transactions** are counted once. A transaction is a duplicate when it arrives with the same date, amount, direction and normalised counterparty as one already held, **and** it came from a different upload batch. Two identical charges on the same day in the same batch are both real and both count.

**Rationale**: FR-036 to FR-038 set the eligibility rules; FR-019 and SC-011 require a transaction present in two overlapping uploads to be counted once. The batch qualifier is what keeps a genuine same-day double charge from being silently collapsed.

**Alternatives considered**:
- *Excluding all refunds* - rejected: a genuinely recurring refund, such as a monthly insurer rebate, is real income and FR-038 only bars a refund from forming a line on its own.
- *De-duplicating on date, amount and counterparty alone* - rejected: collapses legitimate same-day duplicate charges.
- *De-duplicating only on the source transaction identifier* - rejected: FR-023 requires an amount-and-counterparty comparison to be used as well, because identifiers are absent from some transactions.

## R11. Grouping key and the "unidentified source transaction id" rule

**Decision**: The grouping key is `direction + normalised counterparty or source + amount cluster + detected cycle`. The normalised counterparty is derived from the payee or name where present and otherwise from the description, lowercased with whitespace collapsed, non-alphanumeric characters removed, and trailing reference or identifier digits stripped.

**Rationale**: FR-023 requires that a transaction identifier present on only some transactions must not cause those transactions to be treated as unrelated, which is satisfied by never keying on the identifier at all. FR-061 and FR-070 fix the remaining key components.

**Alternatives considered**:
- *Keying on the source transaction id* - rejected: violates FR-023.
- *Keying on the raw description* - rejected: a provider reference that changes per transaction splits one line into many.

## R12. Detection is run on demand, and suggestions are not persisted

**Decision**: Detection runs when the user asks for it, on the page that shows the suggestions. The result is a **read model** produced by the run and held for display. It is not written to the user document.

The only durable addition in this slice is a `UserIdentifiedLine` collection, holding the lines the user records by hand. A re-run replaces the displayed suggestion list with the current run's results and leaves user-identified lines untouched and still visible (FR-046, FR-047, FR-048).

**Rationale**: FR-046 and FR-048 require each run to replace the previous list and forbid retaining an earlier run or reporting a change count - remembering anything across uploads belongs to E3-R3. FR-024 and FR-030 forbid a confirmed or rejected state, so there is nothing about a suggestion worth persisting. Running detection on demand rather than automatically on import keeps the slice free of E3-R2 semantics and satisfies FR-053, which forbids requiring the user to enter or confirm a date.

**Alternatives considered**:
- *Persisting suggestions so they survive a page reload* - rejected: the suggestions are re-derivable in a fraction of a second from the same transactions, and persisting them would create a second copy of financial data to keep in step (constitution IV, minimum data).
- *Running detection automatically at the end of each import* - rejected: it would give the user a result they did not ask for and would blur the boundary with E3-R3, where remembering corrections across uploads belongs.
- *Persisting a detected-line record to satisfy FR-043* - rejected: FR-043 requires a structured log record, not a stored entity. The log is an operational record, not user data.

## R13. Observability records

**Decision**: Each detection run emits a **summary record** and a **structured record per detected line**, through the existing `ILogger` pipeline, in the same style as `StatementImportService`.

The summary carries the history window examined, the number of transactions considered, the elapsed time, the number of candidate groups formed and the number of recurring lines detected (FR-042). Each per-line record carries direction, cadence, amount behaviour, occurrence count and the history window used (FR-043). Neither carries raw statement content, full account numbers or any other secret; the permitted content is counts, amounts, dates and the labels the user already sees (FR-044). No raw statement row content is stored as part of a run (FR-045).

**Rationale**: The spec asks for a diagnosable detection run without retaining statement content, which is exactly the shape the existing import logging already uses, and it keeps the constitution's privacy mandate intact while making a detection fault diagnosable.

**Alternatives considered**:
- *A separate persisted detection-run table* - rejected: it stores financial content beyond the minimum and adds a retention question the slice does not need.
- *Logging only the summary* - rejected: FR-043 requires a record per detected line.

## R14. Where the provider keyword list lives

**Decision**: The recognised provider keyword list is **configuration injected into the detector**, not a constant inside the detection code. It starts with `Klarna`.

**Rationale**: FR-066 requires the list to be held outside the detection code so a provider can be added without changing the detection logic, and it must be matched by containment so that a description such as "Klarna - pay in 3 - Acme Ltd" matches.

**Alternatives considered**:
- *A static array inside the detector* - rejected: contradicts FR-066.
- *Deriving the provider set from the statement format* - rejected: the statement does not name providers.

## R15. Accessibility and the shape of the suggestion list

**Decision**: Present the suggestions as a **semantic list** of `<li>` items, each holding an `<article>` named by its own visible heading. Attribute labels are introduced with `bb:sr-only` text prefixes and the facts are repeated as visible text. The exact dates behind a relative history-window description are revealed through a **hand-rolled disclosure** built from plain HTML with `aria-expanded`, `aria-controls` and `aria-details`. The run outcome is announced through a **live region that is present in the initial markup and empty**, with its contents replaced on each run.

The manual-recording form uses `BbFormFieldSelect` for every select.

These choices were verified against the installed package (BlazorBlueprint 4.3.0, BlazorBlueprint.Icons.Lucide 2.0.2), by decompiling the real components and rendering the real markup rather than reading the documentation alone. Five constraints came out of that verification:

1. **`BbCollapsible` is not used for the exact-dates panel.** It exposes no dedicated parameter for `aria-controls` or for a content `id`; those are only reachable by injecting unmatched attributes, which is not a supported API. It hard-codes `role="region"` on every panel. With one panel per suggestion that is the landmark proliferation the ARIA pattern guidance warns against, and with `ForceMount` on by default the collapsed content stays in the DOM. The disclosure is hand-rolled so that `id`, `aria-controls` and `aria-details` are under our control and the panel leaves the DOM when collapsed.
2. **The `<li>` is not named.** The ARIA role table marks `listitem` as "Do Not Name", and because it is not a name-from-content role an `aria-label` produces a double announcement. The row is named by `<article aria-labelledby>` pointing at the visible `<h3>`, which is the pattern for a disclosure card.
3. **`BbFormFieldSelect` replaces raw `BbSelect`.** It wires `label for` to the trigger, plus `aria-required`, `aria-invalid` and `aria-describedby` pointing at the error text, and it brings `EditContext` integration, helper text and error text. A raw `BbSelect` *can* be labelled, but only by putting an `id` on the `BbSelectTrigger` element as an unmatched attribute, because `BbSelect` exposes no `TriggerId` parameter of its own (unlike `BbCombobox` and `BbMultiSelect`, which do). `BbFormFieldSelect` removes that manual step. The legacy review page wraps `BbSelect` in a bare `BbLabel`, so its association silently fails; that page is replaced in this slice.
4. **Every `bb:` utility in the markup is checked against the shipped stylesheet.** The package stylesheet ships only the utilities the components use, and this repository's own `app.css` is a hand-curated subset of roughly twenty utilities rather than a Tailwind build. A class present in neither has no effect. `bb:gap-x-3` and `bb:gap-y-1` are not shipped (only `bb:gap-x-5` and `bb:gap-y-2` are), so the definition list uses the latter pair; the markup would otherwise have rendered with no gap at all.
5. **The live region is never created conditionally.** A region inserted already populated is not announced as a change. `BbAlert` renders `role="alert"`, which is assertive, and is normally created conditionally, so it is not used for run status. There is no dedicated live-region component in 4.3.0, so the region is hand-rolled as `<div role="status" aria-live="polite" aria-atomic="true">`, which matches the library's own practice in `BbDashboardGrid` and `BbToastProvider`.

**Rationale**: FR-063 and FR-064 require the list to meet the same accessibility standard as the rest of the app: keyboard reachable and operable, each line's attributes conveyed, and no meaning carried by colour or position alone. SC-029 and SC-030 restate this as measurable outcomes. An article with a heading name is what a screen reader announces reliably, and the disclosure pattern gives "exact dates available on demand" (FR-054) without a second screen of dates.

**Alternatives considered**:
- *A data table* - rejected: a table makes the multi-attribute accessible name awkward, because a screen reader announces a cell by cell rather than one coherent line, and the two gap kinds are not parallel columns.
- *An ARIA grid* - rejected: it would demand roving tabindex and custom arrow-key handling that a read-mostly list does not justify.
- *`aria-label` on the `<li>` or the `<article>`* - rejected: produces a double announcement on the list item, and hides descendant content from assistive technology.
- *`BbAccordion`* - rejected: it is the one collapsible family that does supply `aria-controls` on the trigger and an `id` on its content, so it was the strongest accessible candidate, but it fails the same test as `BbCollapsible` because its content also hard-codes `role="region"` per item and its `ForceMount` also defaults to true. Its one-open-at-a-time model is additionally wrong for independent peer suggestions.
- *`BbCollapsible`* - rejected for the reasons above.
- *`BbAlert` for the run status* - rejected: assertive, and conditionally created, so it is silent.
- *Colour-only direction indicators* - rejected: violates SC-030 and FR-063, and a colour-only chip still fails the use-of-colour criterion for a sighted colour-blind user even when it is fully exposed to a screen reader.

## R19. Rendering money and dates

**Decision**: Render dates as `d MMMM yyyy` using `CultureInfo.InvariantCulture`, and amounts through the existing `PotsureMoney` component using `en-GB` sterling formatting with the pound symbol immediately before the figure.

Direction is carried by a text label and an icon whose **shape** differs, not only its hue, so the meaning survives greyscale printing and colour-vision deficiency. Amounts are shown unsigned for an outgoing line; a leading minus sign is not used, because minus signs are announced inconsistently across screen readers and because direction is a named attribute rather than a signed quantity.

**Rationale**: FR-064 requires that the meaning of a suggestion not change with the user's locale, language or screen-reader setting. The invariant date format is the unambiguous form the W3C International guidance recommends, and using the invariant culture makes the locale independence explicit rather than incidental. The pound symbol is announced correctly by every screen reader when it directly precedes the figure, so no label is added over it; a plain text span is a role where naming is prohibited, and an invented label would replace the visible text rather than supplement it.

The application root must declare `lang="en-GB"` so that screen readers use British date conventions. The root currently declares `lang="en"`, which this slice corrects.

**Alternatives considered**:
- *`aria-label` on amounts and dates* - rejected: naming is prohibited for these roles, and an invented label replaces the visible text rather than adding to it.
- *`GBP120.00` instead of `£120.00`* - rejected: a three-letter currency code is announced differently from a symbol.
- *Putting the currency symbol in a CSS pseudo-element* - rejected: the symbol is then absent from the accessibility tree.
- *Numeric date formats* - rejected: ambiguous internationally, and dependent on the reader's locale.

## R20. Focus and live-region behaviour on a re-run

**Decision**: Each row's `<li>` carries `@key`, so the DOM node and the row's expanded state survive a re-render. When a run replaces the whole list, the result is **announced through the status region and focus is left alone**. Focus moves to the list heading only when the element that held focus was destroyed by the replacement.

**Rationale**: A detection run replaces the list wholesale, which is exactly the case where a focused element is removed from the DOM and the browser drops focus to the document body, resetting the keyboard user's position to the top of the page. Announcing and moving focus at the same time produces double speech, and moving focus into a live region is never correct, so the two are kept apart.

**Alternatives considered**:
- *Always moving focus to the results heading* - rejected: it interrupts a user who is reading the list and steals focus on every run.
- *Moving focus into the first suggestion* - rejected: same objection, and it makes a polite status announcement assertive by the movement.
- *No announcement at all* - rejected: the user cannot tell whether the run happened or what it found.

## R16. Detection is read-only

**Decision**: The detection path never writes to imported transactions and never creates, stores or implies a live bank balance. It assigns no budget category, bank pot or tag (FR-027, FR-028, FR-029).

**Rationale**: FR-024 through FR-030 place all of that in later slices or forbid it outright, and the constitution's privacy mandate requires storing the minimum. The detector therefore operates on an immutable snapshot of transactions taken for the run.

**Alternatives considered**:
- *Attaching the detected cadence to each transaction* - rejected: it mutates imported transactions, which FR-028 forbids, and it pre-empts E3-R2.

## R17. Performance approach

**Decision**: Single-pass normalisation and exclusion, hash-based de-duplication, dictionary grouping by counterparty, one sort per group, and a bounded hypothesis scan per cluster. Amount-cluster separation and cycle splitting are linear scans with a recursion depth cap of 3. The one quadratic step, the two-segment scan for a mid-history amount change, is bounded to groups of at most 200 occurrences, beyond which a recursive binary-splitting fallback is used.

The performance test asserts detection over 10,000 transactions completes within **10 seconds**, not the 60 seconds SC-012 permits, so that a large regression fails the build rather than passing silently.

**Rationale**: SC-012 sets 60 seconds for 10,000 transactions. Realistically the algorithm completes in well under a second, so asserting the looser bound would let a 50x regression through unnoticed. The remaining quadratic step is confined to a case that does not occur in practice, since a single recurring line rarely has more than a few hundred occurrences.

**Alternatives considered**:
- *Asserting the full 60-second budget* - rejected: too loose to protect the requirement.
- *Parallelising over counterparty groups* - rejected for now: the deterministic single-threaded result is fast enough, and parallelism adds ordering nondeterminism for no measured benefit. The grouping is structured so it can be added later.

## R18. Test strategy

**Decision**: Test the detector as pure functions over explicitly constructed transaction series, with expectations written out by hand from the spec rather than captured from the implementation.

The suite covers: cadence inference for every supported cycle; the 30th-then-1st drift case; the same counterparty at two amounts and at one amount on two cycles; a price change flagged on one line against two interleaved amounts split into two lines; the typical amount and spread over the measurement window, including the fallback to a line's own window; the two gap kinds; a bounded arrangement from a keyword and from a run that stops; two purchases from one keyword separated; a refund offsetting a line; a duplicate counted once; an irregular income line preserved; and the thresholds in R9.

The measurement window is tested through an injected `TimeProvider`, so the three-month window is deterministic. The Web journey is covered by a Playwright test in the same style as `ImportPlaywrightTests`.

**Rationale**: The constitution requires the budgeting core to be verified independently of the implementation and requires Playwright coverage for key user journeys. A detection algorithm with dozens of edge cases is exactly where hand-written expectations pay off.

**Alternatives considered**:
- *Snapshot testing of the detector output* - rejected: a snapshot only proves the output did not change, not that it is correct.
- *Testing only through the web layer* - rejected: the interesting cases are far cheaper to express at the domain level.

## Constitution re-check after Phase 1 design

| Principle | Post-design result |
|-----------|-------------------|
| I. Code Quality | The detector is a pure static domain API with no I/O; the orchestration service that loads transactions is injected and propagates `CancellationToken`; all new public types carry XML documentation; nullable reference types stay enabled; no new warnings |
| II. Testing | Pure-function unit tests in `Potsure.Recurrence.Tests` with hand-written expectations, orchestration tests in `Potsure.Infrastructure.Tests`, and a Playwright E2E for the suggestion-list journey. No new test packages |
| III. Maintainability | Detection stays in `Potsure.Recurrence`; orchestration in `Potsure.Infrastructure/Features/Recurrence/`; UI in `Potsure.Web/Features/Recurrence/`. The domain entry point is a static `RecurrenceDetection.Detect(DetectionRequest)`; the DI seams are `IUserIdentifiedLineStore` and `IDetectionRunLogger`. `Potsure.Budgeting` **is** touched, to add the shared `RecurrenceCadence` enum; `Potsure.Recurrence` already references `Potsure.Budgeting` for `TransactionKind` and that reference stays |
| IV. Security & Privacy | Detection reads only already-validated imported transactions; the only durable addition is the user-identified line collection inside the existing encrypted per-owner document; hosted authentication and local-only mode are untouched; detection records carry counts, amounts, dates and user-facing labels only. The collection is covered by the existing whole-document deletion path by construction; `UserDataDeletionTests` verifies whole-blob deletion only and is not evidence for per-collection coverage, so a new focused seeded-line deletion test is added |
| V. Documentation | XML docs on all new public members; this research document, the plan, the data model, the contracts and the quickstart are the slice's documentation; an ADR records the detection model change |
| VI. Transparency | The supersession of the legacy detector is recorded explicitly in the plan's gap table, and the retained legacy components and the accepted reporting regression are recorded in the plan's "Reporting regression" section; the slice traces to roadmap entry E3-R1 and product FR-6 to FR-8 |
| Product: Budget model | No category, pot or tag is assigned by detection (FR-027); the legacy review page's confirm-and-assign behaviour is removed from this slice. The legacy detector, estimator, models and pattern services are **retained**, because they remain the engine behind the confirmed plan that the reporting pages read; the accepted consequence is recorded in the plan's "Reporting regression" section |
| Product: Banking scope | Unchanged; one Monzo account, Monzo CSV only |
| Aspire | No new AppHost resource. Detection is in-process; the only Aspire surface is the existing OpenTelemetry pipeline carrying the FR-042 and FR-043 records. No connection strings are constructed |
| Centre package management | No package additions |

**Result**: PASS. No violations, so the Complexity Tracking table remains empty.
