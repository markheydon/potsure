# Feature Specification: Detect recurring patterns

**Feature Branch**: `002-detect-recurring-patterns`

**Created**: 2026-12-31

**Status**: Draft

**Input**: User description: "Parent roadmap specs/discover-categorise/roadmap.md → E3-R1. Refs docs/product-specification.md. Both income and expenses should be processed pretty much the same way: both income and expenses can be made up of multiple recurrent lines from a statement upload. Do not assume a user only has a single source of income such as a monthly wage. They might have recurring income from bank interest, self employment, eBay sales, and so on. Like expenses, different sources could be different periods such as daily, weekly, monthly, quarterly and annually. Periods should be easy for a user to pick common presets (for example weekly, monthly) but the system should also allow flexible situations such as a Klarna pay-in-3 arrangement where a fixed amount happens after a period defined by a start and end date at X amount for Y weeks."

**Programme context**: Epic E3 (Discover and categorise). Parent slice ID E3-R1. Depends on epic E2 (statement import) for imported Monzo transaction history. **In this slice**: detection of recurring income and recurring expense lines from imported transactions, cadence inference, fixed versus variable classification, recurring-pattern suggestion presentation, history coverage labelling, and user recording of a recurring line when the available history is too short for reliable automatic detection. **Out of this slice**: confirming, rejecting, merging or splitting suggestions (E3-R2), assigning budget categories or bank pots (E3-R2), remembering corrections or previous detection runs on re-upload (E3-R3), one-off categorisation (E3-R4), and all budgeting, forecast and reporting outputs (epics E4 and E5).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See the recurring lines in my account (Priority: P1)

A Monzo customer uploads three months of statements and expects the app to read the account and tell them which money movements repeat: the monthly salary credit, the weekly shop, the monthly streaming subscription, the annual insurance payment, and the fortnightly savings transfer. The suggestions describe each line in plain language, so the user recognises their own finances without reading a report.

**Why this priority**: Discovery is the entry point to the whole Discover and categorise epic. Without a list of recurring lines that the user recognises, nothing downstream (confirming, categorising, planning) can happen. This is the minimum viable slice that delivers value on its own.

**Independent Test**: Import a statement set containing a known mix of recurring income and recurring expenses, run detection, and verify the user sees a suggestion for each recurring line, labelled with its direction (money in or money out), its cadence, whether the amount is fixed or variable, and the history window used.

**Acceptance Scenarios**:

1. **Given** the user has imported a statement set covering at least three months, **When** detection runs, **Then** the user sees a suggested recurring line for each recurring money movement found, **Then** each suggestion states whether it is money in or money out, **Then** each suggestion names the counterparty and shows the typical or fixed amount.
2. **Given** the user's account contains both a regular salary credit and smaller irregular credits such as bank interest or marketplace sales, **When** detection runs, **Then** each of these is offered as a separate suggested recurring income line, **Then** the app does not collapse them into a single "income" line, **Then** the user can see each source separately, and **Then** a credit seen only once is not offered as a recurring source (FR-059).
3. **Given** the user's account contains expenses on different cycles such as daily, weekly, monthly, quarterly and annual, **When** detection runs, **Then** each expense is suggested with the cadence that matches its observed cycle, **Then** the user is not forced onto a single common cycle.
4. **Given** a detected recurring line, **When** the user views it, **Then** the app states the history window used to detect it, **Then** the app states any coverage gap in that history, and **Then** the app makes clear that the line is a suggestion awaiting a decision that this slice does not provide.
5. **Given** the same counterparty shows two recurring payments at different amounts, **When** detection runs, **Then** each amount is presented as its own suggested line, **Then** neither line shows a blended or averaged amount, and **Then** the user can tell the two payments apart (FR-061).
6. **Given** the same counterparty shows two recurring payments at the same amount but on different cycles, **When** detection runs, **Then** each cycle is presented as its own suggested line, **Then** each line states its own cadence, and **Then** the two are not merged into a single line representing only one cycle (FR-070).
7. **Given** the user navigates the suggestion list with a keyboard or a screen reader, **When** each suggested line is reached, **Then** the line's direction, cadence, amount behaviour, history window and any coverage gap are announced, and **Then** no meaning on the line depends on colour or position alone (FR-063, FR-064).

---

### User Story 2 - Understand the rhythm of each recurring line (Priority: P2)

The user wants to know how often each recurring line repeats and how predictable its amount is, because that is what determines whether they can plan around it. Some lines repeat on a clock (rent on the 1st, salary on the 28th), some repeat on a cycle (a fortnightly shop), and some repeat in amount but not in date (groceries of varying size).

**Why this priority**: Cadence and fixed-versus-variable are what make the difference between a usable plan and a false promise. A line described only as "recurring" cannot be budgeted. This slice exists to make each suggestion precise enough to be planned against.

**Independent Test**: Import statements containing one fixed-amount monthly line, one fortnightly line, and one variable-amount line with irregular dates, and verify each suggestion reports the correct cadence, the correct fixed or variable classification, and the dates or amount spread that supports that claim.

**Acceptance Scenarios**:

1. **Given** a recurring line whose amount and interval are both stable, **When** the user views the suggestion, **Then** it is described as a fixed amount on the detected cycle, **Then** the amount shown is the observed amount, and **Then** the typical dates within the history window are shown.
2. **Given** a recurring line that repeats every two weeks, **When** the user views the suggestion, **Then** the cadence shown is fortnightly, not fortnight-or-monthly ambiguity, **Then** the number of occurrences in the history window is shown, and **Then** the app does not present it as a monthly line.
3. **Given** a recurring line whose amount varies from occurrence to occurrence (for example groceries), **When** the user views the suggestion, **Then** it is described as variable, **Then** the app shows the typical amount and the range or spread across the most recent three months of imported history, and **Then** it shows the dates on which it occurred so the user can judge the irregularity.
4. **Given** a recurring line whose dates are irregular but whose amount is stable, **When** the user views the suggestion, **Then** the app distinguishes the irregular timing from the stable amount rather than labelling the line as variable-amount.
5. **Given** a suggested income line whose amount varies, **When** the user views the suggestion, **Then** the app shows the typical amount and the observed range measured over the most recent three months of imported history, **Then** the app labels that amount as an estimate, and **Then** the app does not present it as money that will definitely arrive (FR-058).
6. **Given** an income source whose dates and amounts both vary irregularly, **When** the user views the suggestion, **Then** it is described as an irregular source, **Then** the app shows a typical amount, the observed spread and the dates on which each receipt arrived, **Then** that typical amount and spread are measured over the most recent three months of imported history, **Then** the app labels the amount as an estimate, and **Then** the app does not force it into a preset cycle (FR-056, FR-058).
7. **Given** a recurring line detected from a history window shorter than three months, **When** the user views the suggestion, **Then** the app states which period was actually used and **Then** the app states that confidence is reduced compared with a full three-month window.
8. **Given** a recurring line with a period in its history window that the imported statements did not cover and a further period within covered history in which the line did not occur, **When** the user views the suggestion, **Then** the app states each gap separately, **Then** it says which gap is missing history and which is a missed occurrence, and **Then** the user can tell whether to upload more history or to check the account.
9. **Given** the user has imported history spanning more than three months and a recurring line appears only in the older part of that history, **When** detection runs, **Then** the line is still presented as a suggestion, **Then** the app states the older window it was derived from rather than the standard three-month window, and **Then** the older transactions are not discarded from detection (FR-068, FR-069).

---

### User Story 3 - Recognise an arrangement that does not fit a simple cycle (Priority: P3)

The user has a payment arrangement that no preset cycle describes, such as a pay-in-three scheme where a fixed amount is charged three times at fortnightly intervals within a fixed purchase window, or a fixed number of instalments over a stated number of weeks between a start date and an end date. The app must be able to describe this rather than force it into "monthly" or drop it as a one-off.

**Why this priority**: Flexible arrangements are common in real life and the product must not mislabel them, but they are a smaller population than the standard cycles. This story guards against a detection design that only understands presets.

**Independent Test**: Import statements showing a fixed amount charged at fortnightly intervals across a bounded period that does not continue indefinitely, and verify the app describes it as a bounded, finite arrangement with the amount, the number of occurrences and the period covered, rather than as an open-ended fortnightly line or a one-off.

**Acceptance Scenarios**:

1. **Given** a fixed amount recurring at a fixed interval within a bounded period that has ended, **When** detection runs, **Then** the app offers it as a bounded recurring arrangement, **Then** it states the amount, the interval, the number of occurrences and the start and end dates covered, and **Then** it does not imply the arrangement will continue beyond that period.
2. **Given** a pay-in-three style arrangement, **When** the user views the suggestion, **Then** the app shows the three instalments and their dates, **Then** the app shows the total charged, and **Then** the app does not label the arrangement as a one-off purchase.
3. **Given** a bounded arrangement that has ended, **When** the app presents it alongside open-ended recurring lines, **Then** the app keeps it visibly distinct from lines that continue.
4. **Given** a transaction whose description contains a recognised provider keyword such as "Klarna", **When** detection runs, **Then** the app treats it as the start of a bounded arrangement rather than as a one-off or a preset cycle, **Then** it groups the later instalments under that provider, and **Then** it establishes the amount, interval, occurrence count and period from the observed transactions rather than assuming them from the keyword (FR-065, FR-067).
5. **Given** two separate purchases from the same provider, each with its own instalments and its own amounts, **When** detection runs, **Then** each purchase is presented as its own bounded arrangement, **Then** the amounts of one purchase are not merged with the amounts of the other, and **Then** the user can tell the two purchases apart (FR-065).

---

### User Story 4 - Know what the app could not work out (Priority: P4)

The user trusts the suggestions, so the app must be honest where the evidence is thin. A payment that occurs once a year may not be detectable from three months of history, and a genuine one-off purchase may look like the start of a pattern.

**Why this priority**: Overclaiming detection destroys trust faster than detecting less. The product specification explicitly requires that detection limits are disclosed and that genuine one-offs are not forecast. This story protects that trust.

**Independent Test**: Import a statement set where an annual payment occurs once, and a set where a single large purchase occurs, and verify the app either omits these from suggestions or presents them with an explicit low-confidence or insufficient-evidence label rather than asserting a recurrence.

**Acceptance Scenarios**:

1. **Given** the history contains only one occurrence of a payment, **When** detection runs, **Then** the app does not assert that this payment recurs, **Then** if the app shows it at all it is labelled as insufficient evidence or possible one-off, and **Then** the app does not assign a future expectation to it.
2. **Given** the user's uploaded history is shorter than three months, **When** detection runs, **Then** the app states that fewer months are available, **Then** the app does not claim a complete list of recurring lines, **Then** the app tells the user that uploading more history improves suggestions, and **Then** where annual or quarterly income is present the app states that it cannot be confirmed from the available history and that multi-year history would help (FR-060).
3. **Given** the app could not determine the pattern behind a group of transactions, **When** detection runs, **Then** those transactions are left visible to the user rather than silently discarded, **Then** the app does not force them into a pattern it cannot support.
4. **Given** the history is too short for reliable automatic detection, **When** the user identifies a recurring line themselves, **Then** the app asks for a cadence and an amount behaviour, **Then** it allows the history window to be left unset, **Then** a line saved without a history window is shown as having no history window and as identified by the user, and **Then** the app does not display a history window the user did not supply.
5. **Given** the user wants to record income that does not follow a cycle, **When** the user records it themselves, **Then** the app accepts an irregular cadence and a variable amount behaviour, **Then** the app does not require a preset cycle to be chosen, **Then** the line is shown as a user-identified irregular income source, and **Then** the app does not present it as an automatically detected suggestion (FR-057).
6. **Given** an earlier detection run has produced suggestions and the user then uploads more history, **When** detection runs again, **Then** the suggestion list shows the lines detected from the current imported transactions, **Then** a line the user has identified themselves is left unchanged, and **Then** the list does not carry any suggestion from the earlier run.

---

### Edge Cases

- **Multiple income sources**: a user with a monthly wage, fortnightly bank interest, occasional marketplace sales and an irregular freelance invoice receives separate suggestions per source; the app never presents income as a single combined amount, and a source with only one or two occurrences is not asserted to recur. A source seen only once is never proposed as recurring and is given no expectation of repeating (FR-059).
- **Income with no fixed cycle**: self-employment receipts with widely varying dates and amounts are shown as a distinct source with its own history and spread, not forced into a preset cycle. The line is labelled irregular, shows its typical amount, its observed spread measured over the most recent three months of imported history, and the dates on which each receipt arrived (FR-056).
- **Same counterparty, different cycles**: a user pays one provider weekly for a service and the same provider monthly for a different service; suggestions are separated by cycle rather than merged into one line. This applies whether the two payments differ in amount or are the same amount, because the detected cycle forms part of the grouping key (FR-070).
- **Same counterparty, same cycle, different amounts**: two monthly payments to the same payee with different amounts are distinguished rather than merged into a single average. The two are presented as separate recurring lines, one per amount, so neither commitment is hidden inside a blended figure (FR-061).
- **Amount changes mid-history**: a subscription that changes price partway through the window is flagged as a change rather than averaged silently across the whole window.
- **Occurrences drifting by a day**: a payment made on the 30th and then on the 1st of the next month is recognised as the same monthly line rather than as two separate patterns.
- **Weekly line recorded as fortnightly in the file**: a line observed only every two weeks is reported as fortnightly, with the occurrence count shown so the user can spot a mistake.
- **Quarterly and annual lines from a three-month window**: a quarterly or annual payment may not be detectable from three months; the app states the evidence it has rather than asserting a cadence it cannot support. Where that payment is income, the app says so plainly and tells the user that multi-year history would improve detection of it (FR-060).
- **A line that stopped**: a recurring line that occurred several times and then ceased is shown as ending, with its last occurrence date, rather than implying it continues.
- **A line that started recently**: a payment that began only a month ago is shown with the shorter history used and a note that the pattern is not yet established.
- **Duplicate transactions in history**: the same transaction present twice in imported history is counted once when measuring cadence, amount and occurrence counts.
- **Very many transactions in one window**: detection completes and the suggestion list remains navigable rather than rendering every occurrence as a separate item.
- **Every transaction looks recurring**: the app still distinguishes one-off purchases from genuine repetition, and does not present the whole statement as recurring lines.
- **Zero-credit months**: a month with no income does not break a monthly income line; the missing month is reported as a coverage gap of the missed-occurrence kind rather than treated as a change of cycle.
- **Same-day multiple amounts to one payee**: two payments to the same counterparty on the same day for different purposes are kept separate if their amounts differ, and are shown separately.
- **Bounded arrangement inside an otherwise open-ended pattern**: a pay-in-three scheme for one purchase does not turn a weekly subscription into a bounded line.
- **Two purchases from the same provider**: a Klarna arrangement for one purchase and a Klarna arrangement for a later purchase, with different amounts, are presented as two separate bounded arrangements rather than one arrangement with a blended amount. The provider keyword groups the instalments of each purchase, not the provider as a whole (FR-065).
- **Provider keyword in an unrelated description**: a transaction whose description merely mentions a recognised provider, for example a refund or a transfer note, is not on that evidence alone a bounded arrangement; the observed occurrences must still support an arrangement (FR-065, FR-067).
- **Negative and positive amounts on the same day**: a refund that reverses an earlier recurring charge is not counted as evidence of a new recurring line, and may instead offset that line.
- **Date drift across a month boundary**: an occurrence on the 30th followed by one on the 1st is recognised as one monthly line with a tolerated drift, not as a fortnightly or irregular line (FR-051).
- **Dates with no timezone**: statement dates carry no timezone, so the same transaction date always yields the same month boundaries and the same history window regardless of where the user or the server is located (FR-052).
- **A user who never chooses a date**: detection runs and produces a complete suggestion list without the user ever entering, picking or confirming a date (FR-053).
- **A gap the user cannot act on**: a missing history period is reported automatically and detection still completes; the user is never blocked by a prompt to supply dates or periods (FR-055).

## Clarifications

### Session 2026-01-01

- Q: Which imported transactions should be eligible to become part of a detected recurring line? → A: Exclude internal transfers and pot movements; include refunds only when they offset a recurring line.
- Q: When you add a recurring line by hand because the history is too short, what should the app record and show about it? → A: Require cadence and amount behaviour; make the history window optional, and show "no history window" with a user-identification note when it is absent.
- Q: What should the app record about its own detection work so that a problem with it can be diagnosed later? → A: Record a per-run summary and a structured log of each detected line, containing no raw statement content beyond counts, amounts and dates.
- Q: What should happen to previously suggested lines when detection runs again over a newer, larger set of imported transactions? → A: Replace the suggested list with the latest run's results, leaving anything the user has already acted on untouched, and report how many suggestions changed since the previous run. (Superseded: this answer belongs to slice E3-R3 and was removed from E3-R1 in the 2027-01-01 session; see FR-048.)
- Q: How should a gap in the history window be shown when a recurring line simply did not occur for part of that window? → A: Report missing history periods and missed occurrences as two distinct gap kinds, stating for each whether the imported data was absent or the line did not occur.
- Q: Should the user ever be required to type, pick or confirm a date in this slice, or must date entry be absent from the detection flow entirely? → A: Date entry is never required, but the user may optionally supply a date where it is genuinely useful; automatic detection must not depend on any user-supplied date.
- Q: When a monthly payment drifts from the 30th to the 1st, or a monthly line is inferred from uneven gaps, which calendar rule should decide whether it still counts as monthly? → A: Calendar-month anchor with tolerant drift: a monthly line recurs in the same calendar month slot each cycle, tolerating a small drift of a day or two across a month boundary.
- Q: When the app detects a line and labels its history window or coverage gap, whose calendar should those month boundaries follow? → A: Statement-supplied dates as plain calendar dates with no timezone; month boundaries are calendar months.
- Q: When the app reports a history window or a coverage gap, should the user see calendar dates or relative descriptions? → A: Relative wording by default, with exact dates available on demand.
- Q: When a gap exists because the imported statements did not cover a month, what should the app ask of the user? → A: Nothing: the app infers covered months from the imported statements and reports the gap automatically, without interrupting the user.
- Q: How should the app handle income that arrives irregularly in both timing and amount, such as freelance invoices that land on random dates for random amounts, so that it is not forced into a recurring pattern or discarded? → A: Present it as an irregular income source with an irregular cadence, a typical amount, the observed spread and the occurrence dates; do not assert a cycle and do not discard it.
- Q: How should a user record income that is not a recurring pattern, such as a one-off bonus or a sporadic marketplace sale, given that the product specification requires users to be able to record variable and ad-hoc income without forcing it into a recurring pattern? → A: Let the user record a source with an irregular cadence and variable amount behaviour, shown as a user-identified irregular income source, distinct from an automatically detected suggestion.
- Q: When an income source has a varying amount, how should the app present that amount so the user does not mistake it for money that will definitely arrive? → A: Show a typical amount (the central value of observed receipts) together with the range, labelled clearly as an estimate rather than an expected or guaranteed amount.
- Q: How many observed income receipts should the app need before it proposes that source as recurring, rather than treating it as a one-off that may not repeat? → A: At least two observed receipts; a source seen only once is not proposed as recurring and carries no expectation of repeating.
- Q: How should the app handle income that arrives only once or twice a year, such as a yearly bonus or quarterly freelance retainer, when the user has only three months of history? → A: State plainly that annual or quarterly income cannot be confirmed from a short window, tell the user that multi-year history improves detection, and never assert a cadence the evidence cannot support.
- Q: When one counterparty has two recurring payments with different amounts, such as a monthly subscription at £9.99 and a monthly insurance at £24.00, what should the app do with them? → A: Keep them as separate lines, one per distinct amount, and never merge them into a single line showing a blended or averaged amount. (Extended: the same counterparty at the same amount but on different cycles is also kept as separate lines; see the 2027-01-01 session and FR-070.)
- Q: Which term should the app use for the single figure that represents a recurring line whose amount varies, such as groceries or freelance invoices? → A: "Typical amount", explicitly labelled an estimate, paired with the observed spread; the term "average monthly total" is not used in this slice. (Amended: the typical amount and spread are measured over the most recent three months of imported history; see the 2027-01-01 session and FR-008.)
- Q: What level of accessibility must the recurring-pattern suggestion list meet in this slice? → A: Full WCAG-aware UI to the same standard as the rest of the app: keyboard navigable, screen-reader announced, with accessible names on the cadence, amount, history window and gap labels.
- Q: How should the app recognise a bounded arrangement such as a Klarna pay-in-three, where a fixed amount is charged three times at fortnightly intervals between a start date and an end date? → A: Recognise a known provider keyword in the transaction description, such as "Klarna", and treat a matching transaction as the start of a bounded arrangement; where no keyword matches, fall back to inferring a bounded arrangement from a regular run of payments that stops. Where both apply, the keyword takes precedence.
- Q: Should the app identify a bounded arrangement by recognising a known provider keyword in the transaction description, such as "Klarna", rather than by inferring a run of payments that stops? → A: Apply both rules: a recognised keyword marks the arrangement as bounded, and where no keyword matches the app infers a bounded arrangement from a regular run that stops. The keyword takes precedence.
- Q: How should the app decide which period of statement history to examine when it detects recurring lines? → A: Detection runs over all imported history. The most recent three months are the standard window the app presents, and a line detected from older history is still shown with its own shorter window stated.

### Session 2027-01-01

Scope alignment session for slice E3-R1. These clarifications remove requirements that had drifted into the confirm-and-assign slice (E3-R2) and the remember-corrections slice (E3-R3).

- Q: For a recurring line the user has already confirmed or rejected, should this slice require that state to exist and preserve it across detection runs, or should it treat every detected line as an unconfirmed suggestion and leave confirmation entirely to the next slice? → A: Detection-only. This slice detects and displays suggestions only; no confirmed or rejected state exists in E3-R1, and confirmation, rejection, merge and split all belong to E3-R2.
- Q: When the history is too short for reliable automatic detection, is recording a recurring line by hand part of this slice, or does that capability arrive with confirmation in the next slice? → A: In scope as detection-adjacent. The user may record a line with a cadence, an amount behaviour and an optional history window, shown as user-identified; no confirmation semantics, and no budget category or bank pot assignment.
- Q: When the user uploads more statements and detection runs again, should this slice keep a record of the earlier run's suggestions, or simply replace the list with the newest run's results? → A: Replace only. Each run replaces the previous suggestion list with the current run's results; no earlier run is preserved and no change count is reported.
- Q: For a recurring line whose amount varies, such as groceries, should the typical amount and spread be measured over the whole history window, or only over the most recent three months? → A: The recent three months. The typical amount and the observed spread are measured over the most recent three months of imported history; older history is used only to establish that the line recurs and to state its window.
- Q: When two payments to the same counterparty have the same amount but land on different cycles, such as a weekly coffee shop and a monthly subscription from the same merchant, should detection split them into two separate recurring lines? → A: Include the detected cycle in the grouping key. Two payments from the same counterparty at the same amount but on different cycles are presented as two separate recurring lines, each with its own cadence.

## Requirements *(mandatory)*

### Functional Requirements

**Scope and symmetry**

- **FR-001**: The system MUST apply the same detection approach to incoming money and outgoing money, treating both as candidate recurring lines distinguished by direction.
- **FR-002**: The system MUST NOT assume a single income source, a single income amount, or a fixed payday; each recurring income source MUST be detected and presented separately.
- **FR-059**: An income source MUST NOT be proposed as a recurring line on the strength of a single observed receipt; at least two receipts MUST be observed before an income source is proposed as recurring, and an income source seen only once MUST NOT carry any expectation of repeating.
- **FR-003**: The system MUST NOT present multiple recurring income sources as one combined income figure; a suggested income line MUST correspond to one identifiable source of incoming money.
- **FR-004**: The system MUST support multiple recurring expense lines, each with its own cycle, amount behaviour and counterparty.

**Candidate transactions**

- **FR-036**: The system MUST exclude internal transfers and pot movements from detection, because money moving between the user's own accounts and pots is neither income nor expense.
- **FR-037**: The system MUST use only incoming money and outgoing money transactions as candidate occurrences for a recurring line; no other transaction kind may contribute to a line's occurrence count, spacing or amounts.
- **FR-038**: A refund MUST be eligible to offset an existing recurring line, and MUST NOT on its own constitute a recurring line or contribute evidence of a new one.

**Cadence and amount classification**

- **FR-005**: The system MUST infer a cadence for each detected recurring line from the spacing of its occurrences, and MUST support at least: daily, weekly, fortnightly, monthly, quarterly, annually, and irregular (no stable spacing). Cadence inference MUST NOT require the user to supply any date.
- **FR-051**: The system MUST infer a monthly cadence by calendar-month anchoring: occurrences are treated as the same monthly line when they fall in the same calendar month slot in successive cycles, tolerating a drift of a small number of days across a month boundary (for example an occurrence on the 30th followed by one on the 1st of the next month). The system MUST NOT treat such a drift as a change of cadence or as two separate lines.
- **FR-052**: The system MUST treat transaction dates as plain calendar dates carrying no timezone, and MUST derive all month boundaries, history windows and coverage gap boundaries from the dates supplied by the imported statements. The system MUST NOT apply a timezone conversion or a user-locale calendar to those dates.
- **FR-053**: The system MUST NOT require the user to type, pick or confirm a date in order for detection to run or for a suggestion to be shown. Where the user supplies a date voluntarily, for example to describe a bounded arrangement, the system MUST accept it without making any other date a prerequisite.
- **FR-054**: The system MUST present the history window and any coverage gap primarily in relative wording (for example "the last 3 months" or "no statements for February"), and MUST make the exact start and end dates available on demand rather than only in raw-date form.
- **FR-055**: The system MUST infer the periods covered by the imported statements and MUST report any uncovered period as a missing history period without prompting the user for input, and MUST complete detection regardless of whether the user acts on the gap.
- **FR-006**: The system MUST distinguish recurrence (whether the line repeats) from whether its dates are fixed and whether its amount is fixed; each detected line MUST be classified on both dimensions independently.
- **FR-007**: A recurring line whose amount is stable MUST be classified as fixed-amount and MUST show the observed amount.
- **FR-008**: A recurring line whose amount varies between occurrences MUST be classified as variable-amount and MUST show a typical amount together with the observed spread across the history window used. The canonical term for this figure is "typical amount", and the app MUST label it an estimate (FR-062). The typical amount and the observed spread MUST be measured over the most recent three months of imported history; older history MUST be used only to establish that the line recurs and to state the window it was derived from.
- **FR-009**: A recurring line whose amounts are stable but whose dates vary irregularly MUST be classified as fixed-amount with irregular timing, and MUST NOT be labelled variable-amount.
- **FR-056**: An income source whose dates and amounts both vary irregularly MUST be presented as an irregular-income line with an irregular cadence, a typical amount, the observed spread and the occurrence dates; the system MUST NOT force it into a preset cycle and MUST NOT discard it. Its typical amount and observed spread MUST be measured over the most recent three months of imported history (FR-008).
- **FR-010**: The system MUST support at least one cadence beyond the fixed calendar cycles for arrangements where the same amount recurs a stated number of times over a bounded period at a stated interval, such as a pay-in-three arrangement, and MUST represent such a line with its amount, interval, occurrence count and start and end dates covered.
- **FR-065**: The system MUST identify a bounded arrangement by either of two routes. The first is a recognised provider keyword present in the transaction description, such as "Klarna", which marks the transaction as the start of a bounded arrangement and groups later instalments under that provider. The second is inference from a regular run of fixed-amount payments at a fixed interval that stops and does not resume. Where both routes would apply, the provider keyword route MUST take precedence.
- **FR-066**: The set of recognised provider keywords MUST be a configurable list held outside the detection code, so that a provider can be added without changing the detection logic. The keyword match MUST be a containment test against the transaction description, so that a description such as "Klarna - pay in 3 - Acme Ltd" matches.
- **FR-067**: Where a bounded arrangement is identified by provider keyword, the system MUST still establish its amount, interval, occurrence count and start and end dates from the observed transactions, and MUST NOT assume a fixed number of instalments or a fixed interval from the keyword alone.
- **FR-011**: A bounded arrangement whose period has ended MUST be presented as bounded and MUST NOT imply continuation beyond the stated end date.
- **FR-012**: The system MUST NOT present a bounded arrangement as a one-off purchase, and MUST NOT present a genuine one-off purchase as a recurring line.

**Evidence, coverage and confidence**

- **FR-013**: Automatic detection of recurring lines MUST require at least three months of statement history before the app presents its results as a reliable set of recurring lines.
- **FR-014**: When fewer than three months of history are available, the system MUST present only what the available history supports, MUST state the period actually used, and MUST tell the user that uploading more history improves suggestions; the system MUST NOT claim a complete list of recurring lines.
- **FR-068**: The system MUST run detection over all imported history held for the user, and MUST NOT discard imported transactions from consideration because they fall outside the most recent three months. The most recent three months are the standard window the app presents and the basis of the reliable-listing claim in FR-013.
- **FR-069**: Where a recurring line is detected from a period other than the standard three-month window, for example a line that appears only in older uploaded history, the system MUST still present that line, MUST state the window actually used to derive it, and MUST NOT present it as if it were derived from the standard window.
- **FR-060**: The system MUST state that income arriving only once or twice a year cannot be confirmed from a short history window, MUST tell the user that uploading multi-year history improves detection of such income, and MUST NOT assert a cadence for such income that the evidence does not support.
- **FR-015**: Each suggestion MUST state the history window used to derive it and MUST state any coverage gap within that window, including months in which the line did not occur.
- **FR-049**: The system MUST report a missing history period and a missed occurrence as two distinct kinds of gap; a missing history period is one the imported statements did not cover, and a missed occurrence is one within covered history in which the line did not occur.
- **FR-050**: For each gap, the system MUST state which kind it is, so that the user can tell the difference between importing more history and checking the account for a missed payment.
- **FR-016**: A group of transactions for which the system cannot establish a repeating pattern MUST remain visible to the user rather than being silently discarded or forced into an unsupported pattern.
- **FR-017**: The system MUST NOT assign a future expectation, forecast or amount to a line whose evidence is a single occurrence; such a line MUST be labelled as insufficient evidence or possible one-off if shown at all.
- **FR-018**: The system MUST NOT present a genuine one-off purchase as recurring, and MUST distinguish one-off purchases from recurring lines in the suggestion list.
- **FR-019**: The system MUST use each imported transaction at most once when measuring occurrence counts, spacing and amounts, so that a transaction duplicated across uploads does not distort a line's cadence or frequency.
- **FR-020**: Where a line's amount changes partway through the history window, the system MUST indicate the change rather than presenting a single blended figure as if it were stable.
- **FR-021**: Where a line ceased to recur, the system MUST indicate that it ended and MUST show its last occurrence date rather than implying it continues.
- **FR-022**: Where a line began partway through the history window, the system MUST use and state the shorter period actually covered by that line.
- **FR-023**: A source transaction identifier present on only some transactions MUST NOT cause those transactions to be treated as unrelated to the line they belong to; the system MUST use an amount and counterparty based comparison as well as identifier comparison when grouping transactions into a line.
- **FR-061**: Where the same counterparty shows recurring payments at different amounts, the system MUST present them as separate recurring lines, one per distinct amount, and MUST NOT merge them into a single line showing a blended or averaged amount.
- **FR-070**: Where the same counterparty shows recurring payments at the same amount but on different cycles, the system MUST present them as separate recurring lines, one per detected cycle, each stating its own cadence, and MUST NOT merge them into a single line whose cadence represents only one of the cycles.
- **FR-062**: The app MUST use "typical amount" as the single canonical term for the representative figure of a line whose amount varies, MUST label that figure an estimate, and MUST NOT present it as an expected or guaranteed receipt. The app MUST NOT use "average monthly total" or equivalent wording for this figure in this slice.

**Presentation of suggestions**

- **FR-024**: The system MUST present every detected line as an unconfirmed suggestion; this slice MUST NOT establish, store or display a confirmed or rejected state for any line, because confirmation, rejection, merging and splitting belong to slice E3-R2.
- **FR-025**: Each suggested income line MUST show its source description, cadence, amount behaviour, the history window used and any coverage gap.
- **FR-058**: A suggested income line whose amount varies MUST show a typical amount and the observed range across the most recent three months of imported history, and MUST label that amount as an estimate. The system MUST NOT present a varying income amount as an expected or guaranteed receipt (FR-062).
- **FR-026**: Each suggested expense line MUST show its counterparty, cadence, amount behaviour, the history window used and any coverage gap.
- **FR-027**: The system MUST NOT infer, assign or display a budget category, bank pot or tag for any suggested line in this slice; categorisation is a separate later capability.
- **FR-028**: The system MUST NOT remove, reject or alter any imported transaction as a result of detection; detection MUST be read-only with respect to imported transactions.
- **FR-029**: The system MUST NOT create, store or imply any live bank balance, and MUST NOT treat a detected line as money already received or already committed.
- **FR-030**: The system MUST disclose, for each suggested line, that it is an unconfirmed suggestion awaiting a decision that this slice does not itself provide.
- **FR-031**: The system MUST present the suggestion list in a form the user can navigate and act on without reading the underlying transactions, and MUST remain usable when a large number of lines are suggested.
- **FR-032**: The system MUST be able to re-run detection over an updated set of imported transactions without changing anything the user has already recorded within this slice, namely a user-identified line.
- **FR-063**: The suggestion list MUST meet the same accessibility standard as the rest of the application: every suggested line MUST be reachable and operable by keyboard, its direction, cadence, amount behaviour, history window and coverage gap MUST be conveyed to assistive technology with accessible names, and the list MUST NOT rely on colour or position alone to convey meaning.
- **FR-064**: The app MUST NOT rely on a user's locale, language or screen-reader setting to change the meaning of a suggestion. Where the app renders dates, cadence labels or amounts, it MUST present them in a form a screen reader announces unambiguously, and any text the user cannot hear MUST also be available in text form.

**Re-running detection**

- **FR-046**: A detection run MUST replace the previous set of suggested lines with the lines detected from the imported transactions current at the time of the run.
- **FR-047**: A detection run MUST NOT alter a user-identified line, and MUST NOT remove it from view merely because the current run did not detect it.
- **FR-048**: This slice MUST NOT retain the suggestion list of an earlier detection run, and MUST NOT report a count of suggestions changed since a previous run; remembering anything across uploads belongs to slice E3-R3.

**User-led identification with short history**

- **FR-033**: The system MUST allow the user to identify a recurring line themselves when the available history is too short for reliable automatic detection, and MUST record it on the same terms as an automatically detected line, including cadence, amount behaviour and history window.
- **FR-034**: A user-identified line MUST be visibly distinguished from an automatically detected suggestion so the user knows how it was established.
- **FR-035**: The system MUST support the user correcting the cadence or amount behaviour of a user-identified line within the same slice, so that the stored line reflects the user's judgement.
- **FR-039**: A user-identified line MUST require a cadence and an amount behaviour from the user, and MUST allow the history window to be omitted.
- **FR-057**: A user MUST be able to record an income source that is not a recurring pattern, by choosing an irregular cadence and a variable amount behaviour, and the system MUST present it as a user-identified irregular income source. The system MUST NOT require such an income source to be assigned a preset cycle, and MUST NOT present it as an automatically detected suggestion (FR-034).
- **FR-040**: A user-identified line with no history window MUST be displayed as having no history window, with a note that it was identified by the user rather than detected from imported history; the system MUST NOT present a history window the user did not supply.
- **FR-041**: A user-identified line MUST remain within this slice's scope only for recording, display and user correction; confirming or rejecting it and assigning it a budget category or bank pot remain out of scope.

**Observability**

- **FR-042**: The system MUST record a summary for each detection run, comprising the history window examined, the number of transactions considered, the elapsed time, the number of candidate groups formed and the number of recurring lines detected.
- **FR-043**: The system MUST log a structured record for each detected line, comprising its direction, cadence, amount behaviour, occurrence count and the history window used.
- **FR-044**: Detection records and logs MUST NOT contain raw statement content, full account numbers or any other secret; the recorded detail MUST be limited to counts, amounts, dates and the labels the user already sees on the line.
- **FR-045**: The system MUST NOT store raw statement row content as part of a detection run beyond the imported transactions the app already holds (FR-028).

### Key Entities

- **Recurring line**: a single repeating money movement suggested from imported transactions. Attributes: direction (incoming or outgoing), counterparty or source description, cadence, amount behaviour (fixed or variable), fixed amount or typical amount with observed spread, occurrence count, first and last occurrence dates, the history window used, coverage gaps, evidence strength, and whether it was detected automatically or identified by the user. A line carries no confirmed or rejected state in this slice. For a line whose amount varies, the typical amount is labelled as an estimate rather than an expected receipt (FR-058, FR-062).
- **Occurrence**: one imported transaction belonging to a recurring line. Attributes: the transaction date, the amount, and the direction of the movement.
- **Cadence**: the interval between occurrences of a recurring line. Supported values: daily, weekly, fortnightly, monthly, quarterly, annually, irregular, and bounded arrangement (a stated interval for a stated number of occurrences within a stated start and end period). Monthly cadence is inferred by calendar-month anchoring with tolerant drift (FR-051). Irregular is used where neither dates nor amounts follow a stable cycle, including irregular income (FR-056). A bounded arrangement is identified either by a recognised provider keyword in the transaction description or by inference from a run of payments that stops, with the keyword taking precedence (FR-065).
- **Provider marker**: a recognised keyword, such as "Klarna", held in a configurable list and matched by containment against a transaction description. Its presence marks a transaction as the start of a bounded arrangement and groups the later instalments under that provider (FR-065, FR-066). A provider marker does not by itself establish the arrangement's amount, interval, occurrence count or period; those come from the observed transactions (FR-067).
- **History window**: the period of imported history that was examined to detect a line, together with any gaps in coverage within that period. A user-identified line MAY have no history window, in which case it is displayed as having none (FR-040). A history window is bounded by calendar months derived from the imported statement dates, with no timezone applied (FR-052). Detection examines all imported history; the most recent three months are the standard window presented, and a line derived from older history carries its own stated window (FR-068, FR-069).
- **Coverage gap**: a period within the history window that a line does not account for. Two kinds exist and are reported separately: a missing history period, where the imported statements did not cover the period, and a missed occurrence, where covered history contains no occurrence of the line (FR-049, FR-050).
- **Direction**: whether money entered or left the account. Every recurring line has exactly one direction.
- **Counterparty or source**: the payee, merchant, description or origin that identifies the counterparty or income source for a line.
- **Income source**: the origin of incoming money for a line, identified by its source description and, where the statement supplies one, the payer name. Each detected or user-identified income source is distinct from every other, and an income source is never merged into a combined income figure. An income source may be user-identified with an irregular cadence and a variable amount behaviour where it does not follow a cycle (FR-057).
- **Grouping key**: the combination of direction, counterparty or source, amount and detected cycle that identifies which transactions belong to the same recurring line. Two transactions from the same counterparty with different amounts belong to different lines, so a single counterparty may yield several recurring lines (FR-061). Two transactions from the same counterparty at the same amount but on different cycles also belong to different lines, so a single counterparty may yield a weekly line and a monthly line at the same amount, each with its own cadence.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: For a statement set containing at least three months of history, the system identifies at least 95% of deliberately seeded recurring lines across daily, weekly, fortnightly, monthly, quarterly and annual cycles, with no false positive recurring line arising from a seeded genuine one-off.
- **SC-002**: For a statement set containing at least three months of history, the system proposes no recurring line derived from fewer than two observed occurrences.
- **SC-025**: No income source observed only once is proposed as a recurring line or given any expectation of repeating, in 100% of runs, and every income source proposed as recurring rests on at least two observed receipts.
- **SC-003**: The system reports the correct cadence for at least 95% of the recurring lines it identifies when each line is planted at a known cycle, including lines whose occurrences drift by a day near a month boundary.
- **SC-004**: The system classifies the amount behaviour (fixed or variable) correctly for at least 95% of identified lines, and never reports a line with a stable amount as variable.
- **SC-027**: Where the same counterparty shows recurring payments at two different amounts, the system presents two separate recurring lines, one per amount, and neither line shows a blended or averaged figure, in 100% of seeded cases.
- **SC-035**: Where the same counterparty shows recurring payments at the same amount but on two different cycles, the system presents two separate recurring lines, one per cycle, each stating its own cadence, in 100% of seeded cases.
- **SC-022**: An income source with both irregular dates and irregular amounts is presented as an irregular-income line with a typical amount, an observed spread and its occurrence dates, in 100% of seeded cases, and is never forced into a preset cycle.
- **SC-005**: Every suggested line displays the history window it was derived from and any coverage gap within that window, for 100% of suggestions shown.
- **SC-033**: A recurring line present only in imported history older than the most recent three months is still presented as a suggestion, states the window it was derived from, and is not presented as if derived from the standard three-month window, in 100% of seeded cases.
- **SC-034**: No imported transaction outside the most recent three months is excluded from detection for that reason alone, in 100% of runs over a history spanning more than three months.
- **SC-017**: Every coverage gap shown on a suggestion states whether it is a missing history period or a missed occurrence, in 100% of gaps shown.
- **SC-006**: Every suggested line is visibly marked as an unconfirmed suggestion, in 100% of suggestions shown.
- **SC-007**: The system classifies a bounded pay-in-three style arrangement as a bounded recurring arrangement with the correct amount, interval, occurrence count and start and end dates in at least 95% of seeded cases, and never presents such an arrangement as a one-off.
- **SC-031**: A transaction whose description contains a recognised provider keyword is presented as a bounded arrangement rather than a one-off or a preset cycle in 100% of seeded cases, and the arrangement's amount, interval, occurrence count and period match the observed transactions in at least 95% of seeded cases.
- **SC-032**: Two separate purchases from the same provider keyword are presented as two separate bounded arrangements, with no amount from one purchase shown on the other, in 100% of seeded cases.
- **SC-008**: A user with at least three months of history reaches a complete list of suggested recurring lines, including every source of recurring income, within 2 minutes of the detection results appearing, without opening the underlying transactions.
- **SC-009**: A user with less than three months of history is never shown a claim of a complete recurring list, and is shown guidance to upload more history, in 100% of runs.
- **SC-026**: Where annual or quarterly income cannot be confirmed from the available history, the app states that limit and directs the user towards uploading multi-year history, and asserts no unsupported cadence, in 100% of runs.
- **SC-010**: Re-running detection over an updated transaction set alters no user-identified line, in 100% of runs.
- **SC-011**: A transaction that appears in two overlapping statement uploads is counted once towards occurrence counts, spacing and amounts, in 100% of runs.
- **SC-012**: Detection over a statement set of 10,000 imported transactions completes within 60 seconds on a typical self-hosted laptop, and the suggestion list remains navigable.
- **SC-013**: A user-identified line is recorded, displayed and correctable without a history window being supplied, in 100% of manual identification runs, and no manual line ever displays a history window the user did not supply.
- **SC-023**: A user can record an income source with an irregular cadence and a variable amount behaviour, and it is displayed as a user-identified irregular income source rather than an automatic suggestion, in 100% of manual identification runs.
- **SC-024**: Every suggested income line with a varying amount shows a typical amount and an observed range measured over the most recent three months of imported history, and is labelled as an estimate rather than an expected receipt, in 100% of such suggestions shown.
- **SC-028**: Every suggested line whose amount varies is labelled using the term "typical amount", carries an estimate label, and shows a typical amount and observed spread measured over the most recent three months of imported history; no suggestion uses "average monthly total" or equivalent forecast wording for that figure, in 100% of such suggestions shown.
- **SC-014**: Every user-identified line is visibly distinguished from an automatically detected suggestion, in 100% of suggestions shown.
- **SC-015**: Every detection run emits a summary record and one structured record per detected line, in 100% of runs, and no emitted record contains raw statement content or secrets.
- **SC-016**: Re-running detection over an updated transaction set replaces the previous suggestion list with the current run's results and alters no user-identified line, in 100% of runs.
- **SC-018**: A user with at least three months of history reaches a complete list of suggested recurring lines, including every source of recurring income, without typing, picking or confirming a single date, in 100% of detection runs that contain no user-identified line.
- **SC-019**: A monthly line whose occurrences drift across a month boundary is reported with a monthly cadence rather than fortnightly, irregular or two separate lines, in at least 95% of seeded cases.
- **SC-020**: Every suggested line states its history window and any coverage gap in relative wording, and the exact dates remain retrievable on demand, in 100% of suggestions shown.
- **SC-021**: Detection completes and reports a missing history period without prompting the user for any input, in 100% of runs with an uncovered period.
- **SC-029**: Every suggested line is reachable and operable by keyboard alone, and every suggested line's direction, cadence, amount behaviour, history window and coverage gap are announced by assistive technology with an accessible name, in 100% of suggested lines.
- **SC-030**: No suggested line conveys its direction, cadence, amount behaviour, history window or coverage gap by colour or position alone, in 100% of suggested lines shown.

## Assumptions

- The user has imported transactions from the statement import capability (epic E2) before detection runs; this slice consumes imported transactions and does not itself parse statement files.
- Imported transactions already have a single account association, a currency of GBP, a direction, a date, an amount, a counterparty or name, and a source transaction identifier where the statement provided one.
- Only incoming money and outgoing money transactions are candidates for detection; internal transfers and pot movements are excluded, and refunds offset a recurring line rather than forming one (FR-036 to FR-038).
- Detection runs over the transactions currently stored for the user. Users may upload more history later and re-run detection.
- Detection examines all imported history, not only the most recent three months. The most recent three months are the standard window the app presents and the basis of the reliable-listing claim; a line found only in older history is still presented, with its own window stated (FR-068, FR-069).
- Each detection run replaces the previous suggestion list with its own results, while user-identified lines are left unchanged, and no earlier run is retained or compared against the current one (FR-046 to FR-048).
- Amounts are compared in GBP with no currency conversion, consistent with the v1 single-currency constraint.
- A "line" groups transactions that recur at the same counterparty or source with a consistent direction; the grouping evidence and thresholds are an implementation decision for the planning phase, subject to the accuracy criteria above. The detected cycle forms part of the grouping key, so the same counterparty at the same amount yields a separate line per cycle (FR-070).
- Cadence presets offered in the user interface are daily, weekly, fortnightly, monthly, quarterly, annually and irregular, plus a bounded arrangement form. The exact set and wording of interface labels is an implementation decision, provided all values in FR-005 and FR-010 are reachable.
- This slice produces suggestions only. The user acts on them in the later slice (E3-R2) where they are confirmed, merged, split, rejected and assigned to budget categories and bank pots. No confirmed or rejected state exists in this slice (FR-024).
- "Typical amount" is the canonical term for the representative figure of a line whose amount varies, and is always labelled an estimate. It means the central value of the observed amounts across the most recent three months of imported history. Older history is used only to establish that the line recurs and to state the window the line was derived from. The precise definition and any rounding or tie-breaking rules are decided in the planning phase and MUST be documented there, consistent with the requirement to define under/over, gaps, rounding and ties explicitly. For an income line the typical amount is an estimate of what arrived in the past, not an amount expected in the future (FR-058, FR-062).
- Users may upload multi-year history, and are told so where annual or quarterly income cannot be confirmed from the history currently held (FR-060).
- Partial months within the history window are normalised rather than treated as zero activity; the normalisation rule is an implementation decision for the planning phase.
- A missing history period and a missed occurrence are distinct gap kinds and are reported as such on every suggestion (FR-049, FR-050).
- Detection is advisory only. It never moves money, never establishes a live bank balance, and never writes a confirmed plan.
- Each detection run emits a summary record and a structured record per detected line, limited to counts, amounts, dates and the labels already shown to the user, so that a detection fault can be diagnosed without recording raw statement content (FR-042 to FR-045).
- Users can be self-employed with irregular receipts, can hold multiple income sources, and can hold recurring expense lines on any of the supported cycles.
- Income that does not follow a cycle can be recorded by the user as a user-identified irregular income source with an irregular cadence and a variable amount behaviour, so that ad-hoc income is never forced into a preset recurring pattern (FR-057).
- Users may want to describe a bounded arrangement themselves even when the app could not detect it; the manual identification path in FR-033 covers this.
- Bounded arrangements are identified either by a recognised provider keyword in the transaction description or by inference from a run of payments that stops, with the keyword taking precedence. The keyword list is configurable and starts small, so a provider can be added without changing detection logic (FR-065, FR-066). A keyword marks the arrangement; it never supplies the amount, interval, occurrence count or period, all of which come from the observed transactions (FR-067).
- Date handling serves the detection algorithm and the user's reading of the result; it is never a task the user is asked to perform. The user may supply a date voluntarily where it adds clarity, but no date entry is a prerequisite for detection or for any suggestion to appear (FR-053).
- Transaction dates are plain calendar dates with no timezone. Month boundaries, history windows and coverage gap boundaries are calendar months derived from the imported statements, so results are stable across server and user locales (FR-052).
- The history window and coverage gaps are reported in relative wording by default, with exact dates available on demand, to keep the result legible to a low-effort user (FR-054).
- Coverage gaps are inferred from the imported statements and reported without prompting the user for action; detection completes whether or not the user responds (FR-055).
- The suggestion list meets the same accessibility standard as the rest of the application, so that this slice does not introduce an inaccessible island of UI: keyboard operability, accessible names conveying direction, cadence, amount behaviour, history window and coverage gap, and no meaning conveyed by colour or position alone (FR-063, FR-064).
