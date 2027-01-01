# Contract: Recurring suggestion view

**Feature**: `002-detect-recurring-patterns` | **Date**: 2027-01-01

The contract between the detection orchestration in `Potsure.Infrastructure` and the Blazor page in `Potsure.Web`. It covers the page route, the read model the page binds to, the markup shape and its accessibility guarantees, and the manual-recording form.

## Route

| Route | Page | Purpose |
|-------|------|---------|
| `/recurrence/suggestions` | `Potsure.Web.Features.Recurrence.Pages.RecurringSuggestions` | The suggestion list, the run action and the manual-recording form |

The legacy `/recurrence/review` route and its page are **removed** in this slice. That page mixed in E3-R2 behaviour (confirm, merge, split, reject, and assign a category, pot, split and tag), which this slice excludes (FR-024, FR-027, FR-030).

**Consequence of the removal.** The removed page was the only surface in the application that could write `PatternConfirmationState.Confirmed`. With it gone, no confirmed recurring line can be created until E3-R2 ships, so the recurring summary and the FR-20 shortfall warnings have no confirmed rows to read and stay empty in the meantime. The legacy detection engine and the confirmed-plan read path are **retained** so that E3-R2 can build on them and so the reporting pages keep compiling and returning well-formed empty results. See the "Reporting regression" section in [plan.md](../plan.md).

**Inbound links.** Five links point at the removed route and are repointed at `/recurrence/suggestions` in this slice, so no navigation entry 404s:

| File | Line | Reference |
|------|------|-----------|
| `src/Potsure.Web/Components/Layout/AppSidebar.razor` | 57 | Sidebar nav item `Recurring` |
| `src/Potsure.Web/Components/Pages/Home.razor` | 61 | Dashboard card `Recurring` |
| `src/Potsure.Web/Features/Recurrence/Pages/RecurringSummary.razor` | 71 | Income table `Review` link |
| `src/Potsure.Web/Features/Recurrence/Pages/RecurringSummary.razor` | 177 | Expense table `Review` link |
| `src/Potsure.Web/Features/Recurrence/Pages/RecurringSummary.razor` | 316 | `Review suggestions` link |

The `/recurrence/summary` page itself is **retained**. It is the E3-R2 confirmed-state UI, it keeps serving the reporting pages' link to the recurring summary, and it continues to read confirmed rows through `RecurringSummaryQuery`.

## Orchestration surface

```csharp
namespace Potsure.Infrastructure.Features.Recurrence;

public sealed class RecurrenceDetectionService
{
    public async Task<RecurringSuggestionPageModel> GetSuggestionsAsync(
        CancellationToken cancellationToken = default);

    public async Task<RecurringSuggestionPageModel> RunDetectionAsync(
        CancellationToken cancellationToken = default);
}
```

`GetSuggestionsAsync` returns the current view model without running detection. `RunDetectionAsync` runs a fresh detection over the imported transactions and returns the resulting view model. Each run replaces the previous suggestion list (FR-046). Neither call alters a user-identified line (FR-047).

Both methods:

- read only the owner's imported transactions and statement coverage;
- never write to imported transactions (FR-028);
- assign no category, pot or tag (FR-027);
- create no live balance (FR-029).

## Read model

```csharp
public sealed record RecurringSuggestionPageModel
{
    public required IReadOnlyList<RecurringSuggestionView> Suggestions { get; init; }
    public required IReadOnlyList<RecurringSuggestionView> UserIdentifiedLines { get; init; }
    public required IReadOnlyList<UnmatchedTransactionView> UnmatchedTransactions { get; init; }
    public required IReadOnlyList<CoverageGapView> MissingHistoryPeriods { get; init; }
    public required bool HasReliableHistory { get; init; }
    public required string HistoryWindowHeadline { get; init; }
    public required string HistoryWindowGuidance { get; init; }
    public required string? UnconfirmedNotice { get; init; }
    public required bool HasRun { get; init; }
}
```

| Field | Contract |
|-------|----------|
| `Suggestions` | The lines found by the current run, each marked as an unconfirmed suggestion (FR-030) |
| `UserIdentifiedLines` | The lines the user recorded by hand. Shown separately and never presented as automatic suggestions (FR-034, FR-057) |
| `UnmatchedTransactions` | Transactions the detector could not place in a line. Shown so they stay visible rather than being silently discarded (FR-016) |
| `MissingHistoryPeriods` | Months the uploads did not cover, each labelled as missing history (FR-049, FR-050) |
| `HasReliableHistory` | True when at least three months of history are covered (FR-013) |
| `HistoryWindowHeadline` | Relative wording for the window examined, for example "the last 3 months" (FR-054) |
| `HistoryWindowGuidance` | The guidance shown when the history is short: that fewer months are available, that the list is not complete, and that uploading more history improves suggestions (FR-014). Where annual or quarterly income is present, that it cannot be confirmed from the available history and that multi-year history would help (FR-060) |
| `UnconfirmedNotice` | The statement that these are unconfirmed suggestions awaiting a decision this slice does not provide (FR-030) |
| `HasRun` | False before the first run, so the page can distinguish "not run yet" from "run and found nothing" |

## Per-suggestion view

```csharp
public sealed record RecurringSuggestionView
{
    public required string Id { get; init; }
    public required RecurringDirection Direction { get; init; }
    public required string DirectionLabel { get; init; }
    public required string Label { get; init; }
    public required string CadenceLabel { get; init; }
    public required string AmountSummary { get; init; }
    public required bool AmountIsEstimate { get; init; }
    public required string HistoryWindowLabel { get; init; }
    public required IReadOnlyList<string> ExactDates { get; init; }
    public required IReadOnlyList<string> GapLabels { get; init; }
    public required string OriginLabel { get; init; }
    public required string UnconfirmedNotice { get; init; }
    public required string TitleId { get; init; }
    public required int OccurrenceCount { get; init; }
    public required string OccurrenceSummary { get; init; }
    public string? BoundedDetail { get; init; }
    public bool AmountChanged { get; init; }
    public string? AmountChangeNote { get; init; }
}
```

| Field | Contract |
|-------|----------|
| `DirectionLabel` | "Money in" or "Money out". Direction is always carried in text, never by colour alone (SC-030) |
| `CadenceLabel` | Human wording for the cadence, for example "Every 2 weeks" or "Monthly (about the 28th)" |
| `AmountSummary` | For a fixed line, the observed amount. For a variable line, the typical amount with the spread, for example "Typically £42.00, usually £35.00 to £58.00" |
| `AmountIsEstimate` | True for a variable line. The figure is labelled an estimate and is never presented as money that will arrive (FR-058, FR-062) |
| `HistoryWindowLabel` | Relative wording (FR-054) |
| `ExactDates` | The exact dates behind the relative wording, revealed on demand |
| `GapLabels` | One entry per gap, each naming its kind (FR-050) |
| `OriginLabel` | "Detected from your statements" or "Identified by you" (FR-034) |
| `UnconfirmedNotice` | The per-line statement that this is an unconfirmed suggestion (FR-030) |
| `TitleId` | The element id of the row's heading, used by the row's `aria-labelledby` |
| `OccurrenceSummary` | The number of occurrences and, for an irregular line, the dates it occurred on |
| `BoundedDetail` | For a bounded arrangement: the amount, the interval, the number of occurrences and the period covered (FR-010) |
| `AmountChangeNote` | Where the amount changed partway through, what it changed from and to (FR-020) |

## Markup shape

The list is a **semantic list** of articles, not a table and not a stack of unlabelled cards.

```razor
@* The heading doubles as the list's accessible name and the focus fallback target. *@
<h2 id="suggestions-heading" tabindex="-1" class="bb:text-lg bb:font-semibold">
    Suggested recurring lines
</h2>

<ul aria-labelledby="suggestions-heading"
    class="bb:flex bb:flex-col bb:gap-4 bb:list-none bb:p-0">
    @foreach (RecurringSuggestionView suggestion in Model.Suggestions)
    {
        <li @key="suggestion.Id">
            <article aria-labelledby="@($"sugg-{suggestion.Id}-title")"
                     class="bb:flex bb:flex-col bb:gap-3 bb:rounded-lg bb:border bb:p-4">
                <h3 id="@($"sugg-{suggestion.Id}-title")" class="bb:font-semibold">
                    @suggestion.Label
                </h3>

                @* Direction: text plus icon plus colour. Text is the primary carrier. *@
                <p class="bb:flex bb:items-center bb:gap-2">
                    <LucideIcon Name="@(suggestion.Direction == RecurringDirection.Incoming ? "trending-up" : "trending-down")"
                                AriaLabel="@suggestion.DirectionLabel" />
                    <span class="bb:sr-only">Direction: </span>
                    <span>@suggestion.DirectionLabel</span>
                </p>

                <p><span class="bb:sr-only">Cadence: </span>@suggestion.CadenceLabel</p>
                <p><span class="bb:sr-only">Amount: </span>@suggestion.AmountSummary</p>
                <p><span class="bb:sr-only">History window used: </span>@suggestion.HistoryWindowLabel</p>

                @if (suggestion.GapLabels.Count > 0)
                {
                    <ul class="bb:flex bb:flex-col bb:gap-1 bb:list-none bb:p-0"
                        aria-label="@($"Coverage gaps for {suggestion.Label}")">
                        @foreach (string gap in suggestion.GapLabels)
                        {
                            <li class="bb:flex bb:items-center bb:gap-2">@gap</li>
                        }
                    </ul>
                }

                @* Disclosure: plain HTML, not BbCollapsible. See the note below. *@
                <button type="button"
                        aria-expanded="@(_expanded.Contains(suggestion.Id) ? "true" : "false")"
                        aria-controls="@($"sugg-{suggestion.Id}-detail")"
                        aria-details="@($"sugg-{suggestion.Id}-detail")"
                        class="bb:inline-flex bb:items-center bb:gap-1 bb:text-sm bb:underline">
                    <LucideIcon Name="chevron-down" aria-hidden="true" />
                    Show exact dates for @suggestion.Label
                </button>

                @if (_expanded.Contains(suggestion.Id))
                {
                    <div id="@($"sugg-{suggestion.Id}-detail")">
                        <dl class="bb:grid bb:grid-cols-[auto_1fr] bb:gap-x-5 bb:gap-y-2">
                            @foreach (string date in suggestion.ExactDates)
                            {
                                <dt>Observed</dt>
                                <dd>@date</dd>
                            }
                        </dl>
                    </div>
                }

                <p class="bb:text-xs">@suggestion.UnconfirmedNotice</p>
            </article>
        </li>
    }
</ul>
```

**Component choice**: `BbButton` for actions, `BbBadge` where a chip is wanted, `BbAlert` for a page-level message that is not a live-region announcement, `BbFormFieldSelect` for the manual form's selects, `LucideIcon` for the direction and gap icons, and `bb:`-prefixed utilities for layout. All are from BlazorBlueprint 4.3, already referenced by `Potsure.Web`.

### Verified component constraints

These were checked against the installed package (BlazorBlueprint 4.3.0, BlazorBlueprint.Icons.Lucide 2.0.2) and must be respected:

| Constraint | Detail |
|------------|--------|
| **Do not use `BbCollapsible` for the exact-dates panel** | It exposes **no dedicated parameter** for `aria-controls` or for a content `id`, and it hard-codes `role="region"` on every panel. The two omissions are only reachable by injecting unmatched attributes, which is not a supported API. With one panel per suggestion the hard-coded `role="region"` is the landmark proliferation the ARIA pattern guidance warns about, and with `ForceMount` on by default the collapsed content stays in the DOM. The disclosure is hand-rolled with plain HTML so `id`, `aria-controls` and `aria-details` are under our control, and the panel is removed from the DOM when collapsed |
| **Do not use `BbAccordion` for the exact-dates panel either** | `BbAccordion` is the one collapsible family that *does* provide `aria-controls` on its trigger and an `id` on its content, so it was evaluated as the accessible alternative. It fails the same test as `BbCollapsible`: its content also hard-codes `role="region"`, one per item, and its `ForceMount` also defaults to true. Its one-open-at-a-time model is also wrong for independent peer suggestions |
| **Do not name the `<li>`** | The ARIA role table marks `listitem` as "Do Not Name". An `aria-label` on the `<li>` produces a double announcement, because `listitem` is not a name-from-content role. The row is named by its `<article aria-labelledby>` instead, pointing at the visible `<h3>` |
| **Use `bb:sr-only` prefixes, not `aria-label` on the row** | The attribute labels stay in the reading flow, the visible text satisfies "Label in Name", and each attribute is unambiguously introduced. `bb:sr-only` ships in `blazorblueprint.css`; this repository's own `app.css` is a hand-curated subset with no `sr-only`, so the `bb:` prefix is required |
| **Use `BbFormFieldSelect` for every form select** | It wires `label for` to the trigger, plus `aria-required`, `aria-invalid` and `aria-describedby` pointing at the error text, and it brings `EditContext` integration, helper text and error text with no manual id plumbing. A raw `BbSelect` **can** be labelled, but only by putting an `id` on the `BbSelectTrigger` element as an unmatched attribute, because `BbSelect` exposes no `TriggerId` parameter of its own (unlike `BbCombobox` and `BbMultiSelect`, which do). `BbFormFieldSelect` removes that manual step, so it is the right choice here |
| **`BbLabel` without `For` does not associate** | The legacy review page wraps `BbSelect` in a bare `BbLabel`, so the association silently fails. That page is replaced in this slice |
| **`LucideIcon` always needs `AriaLabel` or `aria-hidden`** | It renders `role="img"`, so an icon with neither is announced as an unnamed image |
| **Verify every `bb:` utility exists** | The package stylesheet ships only the utilities the components use. Any `bb:` class not present in `blazorblueprint.css` has no effect, and unprefixed utilities must come from this repository's own `app.css`, which is a hand-curated subset of roughly twenty utilities rather than a Tailwind build, so an unprefixed `gap-x-3` would also have no effect. Every `bb:` utility in the markup above was checked against the shipped stylesheet. Note that `bb:gap-x-3` and `bb:gap-y-1` are **not** shipped (only `bb:gap-x-5` and `bb:gap-y-2` are), which is why the definition list uses the latter pair |

**Why not a data table**: a table makes the per-line accessible name awkward, because a screen reader announces a cell by cell rather than one coherent line. The spec requires each line's attributes to be conveyed with accessible names (FR-063). A grid is worse still, since it would require roving tabindex and custom arrow-key handling that a read-mostly list does not justify.

**Why an article per row**: the ARIA pattern for a disclosure card nests the disclosure button inside an `article`, so the summary may hold headings and rich content while the button keeps a concise name. That matches the suggestion row exactly.

**Why plain HTML for the expander**: `aria-details` preserves the structure of the revealed content rather than flattening it to a string, which is what a definition list of dates needs, and it does not contribute to the accessible name.

### Announcing the run outcome

The page carries a **live region that is present in the initial markup and empty**, whose contents are replaced on each run:

```razor
<div id="detection-status" role="status" aria-live="polite" aria-atomic="true">
    @if (_statusMessage is not null)
    {
        <span @key="_statusToken">@_statusMessage</span>
    }
</div>
```

The live region is **not** created conditionally. A region inserted already populated is not announced as a change, so a conditionally rendered status element is silent. The `@key` makes a repeated identical message register as a change, because a plain re-render of the same text does not.

The whole message goes inside the region, not just the varying count, so the announcement is not a bare number. The results list itself carries no `aria-live`, because a list of results is not a status update. The busy container carries `aria-busy="true"` while a run is in progress so intermediate updates are suppressed.

`BbAlert` is **not** used for the run status. It renders `role="alert"`, which is assertive, and it is normally created conditionally, which is the silent-insertion problem above. `BbAlert` remains appropriate for a static page-level message.

### Focus handling when a run replaces the list

Each row's `<li>` carries `@key`, so the DOM node and the row's disclosure state survive a re-render. When the whole list is replaced, the outcome is **announced through the status region and focus is left alone**, rather than moving focus into the list. Moving focus and announcing at the same time produces double speech, and moving focus into a live region is never correct.

If the element that held focus was destroyed by the replacement, focus is restored to the list heading, which carries `tabindex="-1"` for that purpose. `FocusAsync` is called from `OnAfterRenderAsync`, since it is JS interop that needs the element to exist.

### Colour, text and icon

Direction and each of the two gap kinds are carried by **three channels: text, icon and colour**. Text is the primary carrier, because a green and red chip that is fully exposed to a screen reader still fails the "use of colour" criterion for a sighted colour-blind user. The direction icons differ in geometry rather than only in hue, so they survive greyscale printing and colour-vision deficiency.

The two gap kinds are distinguished by **distinct text labels** ("History period missing" and "Expected payment not seen") and distinct icons, never by position or colour alone (FR-050, SC-030).

Where the direction needs a colour, the colour comes from a product token pair added to `potsure-components.css` rather than from a package utility that may not exist.

## Manual-recording form

The user records a line by hand when the history is too short for reliable automatic detection (FR-033).

```csharp
public sealed record ManualRecurringLineInput
{
    public required string Label { get; init; }
    public required RecurringDirection Direction { get; init; }
    public required RecurrenceCadence Cadence { get; init; }
    public required RecurringAmountBehaviour AmountBehaviour { get; init; }
    public decimal? FixedAmount { get; init; }
    public decimal? TypicalAmount { get; init; }
    public DateOnly? HistoryWindowStart { get; init; }
    public DateOnly? HistoryWindowEnd { get; init; }
}
```

| Rule | Requirement |
|------|-------------|
| `Cadence` is required; `Irregular` is a valid choice, and no preset cycle is forced on the user | FR-039, FR-057 |
| `AmountBehaviour` is required | FR-039 |
| The history window is optional and may be left unset | FR-039, FR-040 |
| A line saved with no window displays "No history window" and "Identified by you", and never displays a window the user did not supply | FR-040 |
| The line is displayed as a user-identified irregular income source when the cadence is `Irregular` and the direction is incoming | FR-057 |
| The user may correct the cadence or amount behaviour afterwards | FR-035 |

**Form fields**: a text input for the label; a `BbFormFieldSelect` for the direction; a `BbFormFieldSelect` for the cadence, offering every supported value including `Irregular`; a `BbFormFieldSelect` for the amount behaviour; a numeric input for the amount, shown for the chosen behaviour; and two optional date inputs for the window, with a clear control that leaves the window unset.

**Error handling**: a submission without a label, cadence or amount behaviour is rejected with a message on the relevant field. `BbFormFieldSelect` wires the error text through `aria-describedby` and sets `aria-invalid` on the trigger.

**Correction**: the cadence and amount behaviour of a user-identified line are corrected inline, in a disclosure within the row, so the user keeps the context of the line they are correcting. A dialog is not used, because a dialog is a change of context and a two-field correction does not justify one.

## Run action

A "Run detection" button starts a run. While a run is in progress the page shows a loading state and the busy container carries `aria-busy="true"`; on completion the list is replaced by the new results and the status region announces the outcome. The user is never asked for a date, a period or a confirmation before or during a run (FR-053, FR-055).

## Accessibility guarantees

| Guarantee | Requirement |
|-----------|-------------|
| Every suggested line is reachable and operable by keyboard alone | FR-063, SC-029 |
| Each line's direction, cadence, amount behaviour, history window and coverage gap are announced | FR-063, SC-029 |
| No meaning depends on colour or position alone | FR-063, SC-030 |
| The meaning of a suggestion does not change with the user's locale, language or screen-reader setting; dates, cadence labels and amounts are rendered so a screen reader announces them unambiguously | FR-064 |
| Anything not audible is also available in text | FR-064 |

**Rendering rules for the page**:

- **Dates** are rendered as `d MMMM yyyy`, for example "1 January 2026", using `CultureInfo.InvariantCulture`. This is the format the W3C International guidance calls unambiguous, and using the invariant culture makes the independence from the user's locale explicit. The invariant formatter is added alongside `UkCurrencyDisplay`.
- **Amounts** are rendered through `PotsureMoney`, which formats sterling as `£1,234.56` using `en-GB`. The pound symbol immediately precedes the figure with no space, which every screen reader announces correctly. A leading minus sign is not used for direction, because minus signs are announced inconsistently; direction is carried by text instead.
- **Cadence labels** are written out in full: "Every day", "Every week", "Every 2 weeks", "Every month", "Every 3 months", "Every year", "No regular pattern", "A fixed number of payments".
- **The direction** always carries a text label, and the icon differs in shape as well as in hue, so the meaning survives greyscale and colour-vision deficiency.
- **`<html lang="en-GB">`** is required on the app root, so that screen readers use British date conventions. The root currently declares `lang="en"`, which this slice corrects.
- **Amounts are not given an `aria-label`.** For a plain text span, naming is prohibited, and an invented label would replace the visible text rather than add to it.

## What this contract deliberately does not cover

| Not here | Belongs to |
|----------|------------|
| Confirming, rejecting, merging or splitting a suggestion | E3-R2 |
| Assigning a budget category, a bank pot or a tag | E3-R2 |
| Remembering corrections or previous detection runs on re-upload | E3-R3 |
| One-off categorisation | E3-R4 |
| Budgeting, forecast and reporting outputs | E4, E5 |
