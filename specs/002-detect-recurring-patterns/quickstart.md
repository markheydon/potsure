# Quickstart: Detect recurring patterns

**Feature**: `002-detect-recurring-patterns` | **Date**: 2027-01-01

Runnable validation scenarios that prove slice E3-R1 works end to end. Each scenario states the prerequisite, the command, and the expected outcome. The detection vocabulary is defined in [contracts/recurrence-detection.md](./contracts/recurrence-detection.md) and the data model in [data-model.md](./data-model.md).

## Prerequisites

- .NET 10.0 SDK, pinned by `global.json`.
- A working checkout with the feature branch checked out:

```bash
cd /workspaces/potsure
git branch --show-current   # expect: 002-detect-recurring-patterns
```

- No external services are needed. Detection runs over imported transactions held in the user's own state document; the file-backed document store is used in tests.
- No NuGet packages are added by this slice. If `dotnet restore` reports a missing package, the change is out of step with `Directory.Packages.props` and must be investigated, not worked around.

## V1. Build and format gates

```bash
dotnet build Potsure.slnx -c Release -warnaserror
dotnet format Potsure.slnx --verify-no-changes
bash scripts/verify-no-em-dash.sh
```

**Expected**: all three commands succeed with no warnings. A warning here is a constitution Principle I failure.

## V2. Detection algorithm unit tests

```bash
dotnet test tests/Potsure.Recurrence.Tests/Potsure.Recurrence.Tests.csproj -c Release
```

**Expected**: the suite passes. It covers, at minimum:

| Area | Assertion |
|------|-----------|
| Cadence | A weekly, fortnightly, monthly, quarterly and annual series each yields the expected cadence |
| Calendar drift | A series on the 30th followed by the 1st yields `Monthly` and one line, not two (FR-051, SC-019) |
| Two amounts | One counterparty paying two different amounts monthly yields two suggestions, neither blended (FR-061, SC-027) |
| Two cycles | One counterparty paying the same amount weekly and monthly yields two suggestions with their own cadences (FR-070, SC-035) |
| Amount behaviour | A stable amount with irregular dates yields `Fixed` and an irregular cadence, never variable (FR-009) |
| Typical amount | A variable line's typical amount is the median over the measurement window, with an interquartile spread (FR-008) |
| Measurement window | The typical amount uses the most recent three months; older occurrences only establish recurrence (FR-008) |
| Window fallback | A line with no occurrence in the measurement window still reports a typical amount from its own window (FR-069) |
| Gap kinds | A missing history month and a missed occurrence are reported as two different kinds (FR-049, FR-050) |
| Bounded, keyword | A "Klarna" description yields a bounded arrangement whose amount, interval, count and period come from the observed transactions (FR-067) |
| Bounded, inferred | A regular fixed-amount run that stops yields a bounded arrangement (FR-065) |
| Bounded, separated | Two purchases from one keyword yield two arrangements with no shared amount (SC-032) |
| Refund | A refund offsets its line and never forms one (FR-038) |
| Duplicate | A transaction in two uploads is counted once (FR-019, SC-011) |
| Income floor | An income source seen once is not proposed and carries no expectation of repeating (FR-059, SC-025) |
| Irregular income | An income source with irregular dates and amounts is kept, with a typical amount, a spread and its occurrence dates (FR-056, SC-022) |
| Read-only | A detection run leaves the imported transactions unchanged (FR-028) |
| No categories | No suggestion carries a category, pot or tag (FR-027) |

## V3. Orchestration and persistence tests

```bash
dotnet test tests/Potsure.Infrastructure.Tests/Potsure.Infrastructure.Tests.csproj -c Release
```

**Expected**: the suite passes. It covers:

| Area | Assertion |
|------|-----------|
| Run replaces the list | A second run over an updated transaction set replaces the suggestion list (FR-046, SC-016) |
| User lines survive | A run alters no user-identified line and does not remove it from view (FR-047, SC-010) |
| Manual recording | A line is saved with a cadence, an amount behaviour and an optional window (FR-033, FR-039) |
| Manual correction | The cadence and amount behaviour of a user-identified line can be corrected (FR-035) |
| No window | A line saved with no window displays "no history window" and is marked as identified by the user (FR-040, SC-013) |
| Irregular income, manual | A line recorded with an irregular cadence and a variable amount is shown as a user-identified irregular income source (FR-057, SC-023) |
| Document round trip | The user-state document survives a save and reload with the new collection intact (schema version 4) |
| Observability | Each run emits a summary record and one record per detected line, and neither contains raw statement content (FR-042 to FR-045, SC-015) |
| Deletion | The new collection is removed with the rest of the user's data |

## V4. Performance scenario

```bash
dotnet test tests/Potsure.Recurrence.Tests/Potsure.Recurrence.Tests.csproj -c Release \
  --filter "FullyQualifiedName~Performance"
```

**Expected**: the run completes and the assertion reports a time under **10 seconds** for 10,000 transactions. SC-012 permits 60 seconds; the tighter bound is deliberate, so a large regression fails the build rather than passing silently.

## V5. End-to-end journey

```bash
dotnet test tests/Potsure.Web.Tests/Potsure.Web.Tests.csproj -c Release \
  --filter "Category=Playwright"
```

If Playwright browsers are not installed in the environment, run once with `POTSURE_SKIP_PLAYWRIGHT=1` to skip, then install:

```bash
dotnet run --project tests/Potsure.Web.Tests -c Release -- playwright install chromium
```

**Expected**: the suite passes. The detection journey asserts:

| Area | Assertion |
|------|-----------|
| Run | The user can start a detection run and the results appear |
| Direction | Each line states whether it is money in or money out (FR-001) |
| Cadence | Each line states its cadence (FR-005) |
| Amount behaviour | Each line states whether the amount is fixed or variable (FR-006) |
| Window | Each line states the history window it was derived from (FR-015) |
| Gaps | Each line states any coverage gap and which kind it is (FR-050) |
| Unconfirmed | Each line is marked as an unconfirmed suggestion (FR-030, SC-006) |
| No date entry | The journey types, picks or confirms no date to complete (FR-053, SC-018) |
| Accessibility | Every suggested line is reachable by keyboard and its attributes are announced with an accessible name (FR-063, SC-029) |
| Accessible names | Each row's `<article>` is named by its visible heading, and the attribute labels use `bb:sr-only` prefixes rather than an invented name (FR-063) |
| Live region | The run status is announced by a live region that is present in the initial markup, and a repeated identical message still announces (FR-064) |
| Focus | A run that replaces the list does not leave the keyboard user at the top of the page (FR-063) |
| Colour independence | No line's meaning depends on colour or position alone (SC-030) |
| Irregular income | An irregular income source appears with a typical amount, a spread and its occurrence dates (FR-056) |
| Short history | With less than three months of history the page states the period used, does not claim a complete list, and says uploading more history improves suggestions (FR-014, SC-009) |

## V6. Manual walkthrough

Start the app and follow the journey by hand:

```bash
aspire start --project src/Potsure.AppHost/Potsure.AppHost.csproj --non-interactive
```

Then:

1. Open the app, upload a Monzo statement set covering at least three months, and let the import finish.
2. Open **`/recurrence/suggestions`**.
3. Press **Run detection**.

**Expected**: the list shows one entry per recurring line found, each with a direction label, a cadence, an amount, a history window and any gaps. Each entry states that it is an unconfirmed suggestion. Nothing on the page asks for a date, a category, a pot or a confirmation.

4. Select **Show exact dates** on a line.

**Expected**: the exact dates appear, and the trigger behaves as a disclosure control under keyboard and screen-reader navigation. The expanded panel is associated with the button that opens it.

5. Record a line by hand through the manual form, choosing an irregular cadence and a variable amount for an income source, and leave the history window unset.

**Expected**: the line appears in the user-identified section marked as identified by you, showing no history window, and is not presented as an automatically detected suggestion. Each select in the form announces its own label, and submitting without a cadence or an amount behaviour shows the error against the offending field.

6. Run detection again.

**Expected**: the detected list is replaced by the new results. The user-identified line is unchanged and still visible. The outcome is announced without the keyboard position jumping to the top of the page.

7. Navigate the whole list with the keyboard alone.

**Expected**: every line is reachable and operable, and each line's direction, cadence, amount behaviour, history window and gap are announced.

## V7. Privacy and honesty spot checks

After a run, confirm:

| Check | Requirement |
|-------|-------------|
| The detection log records contain counts, amounts, dates and user-facing labels only, with no statement rows or account numbers | FR-044 |
| No budget category, bank pot or tag appears anywhere on the suggestions page | FR-027 |
| No live balance or "money already received" wording appears | FR-029 |
| The word "average monthly total" appears nowhere on the page | FR-062 |
| A variable line's amount is labelled an estimate | FR-058, FR-062 |

## V7b. Rendering and locale checks

| Check | Requirement |
|-------|-------------|
| Dates read as "1 January 2026", not as a numeric or culture-dependent form | FR-064 |
| Amounts read as "£120.00", with the pound symbol directly before the figure and no minus sign on an outgoing line | FR-064 |
| The app root declares `lang="en-GB"` | FR-064 |
| Every `bb:` utility used in the new markup is present in `blazorblueprint.css` | rendering correctness |
| Every select in the manual form has its label associated with the control | FR-063 |

## V7c. Legacy path and navigation regression checks

This slice removes the legacy review page but retains the legacy detection engine, the confirmed-plan
read path and the reporting pages that depend on them. These checks confirm that nothing on those
paths was broken by the removal.

| Check | Expected | Requirement |
|-------|----------|-------------|
| `/recurrence/review` | The route no longer exists and no link in the app points at it | slice scope |
| The sidebar `Recurring` item | It navigates to `/recurrence/suggestions`, not to a 404 | slice scope |
| The dashboard `Recurring` card | It navigates to `/recurrence/suggestions`, not to a 404 | slice scope |
| The three `Review` links on `/recurrence/summary` | Each navigates to `/recurrence/suggestions` | slice scope |
| `/recurrence/summary` | The page still loads and shows its empty confirmed sections without error | legacy retained |
| `/reports/budget-balance` and `/reports/runway` | The pages still load and render with no confirmed recurring rows, rather than failing | legacy retained |
| A user-state document written at version 3 | It loads, migrates to version 4, and its `UserIdentifiedLines` collection is an empty list rather than null | schema migration |
| A user-identified line, after the owner's data is deleted | The collection is empty | deletion coverage |
| The legacy `Potsure.Recurrence` unit tests | They still pass unchanged, because the legacy detector is retained | legacy retained |

## V8. Full suite

Before a pull request:

```bash
dotnet test Potsure.slnx -c Release
```

**Expected**: the whole suite passes, including the suites above and the import slice's own tests.
