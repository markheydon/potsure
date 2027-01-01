# Feature Specification: Detect recurring patterns

**Feature Branch**: `002-detect-recurring-patterns`

**Created**: 2026-12-31

**Status**: Draft

**Input**: User description: "Parent roadmap specs/discover-categorise/roadmap.md → E3-R1. Refs docs/product-specification.md. Both income and expenses should be processed pretty much the same way: both income and expenses can be made up of multiple recurrent lines from a statement upload. Do not assume a user only has a single source of income such as a monthly wage. They might have recurring income from bank interest, self employment, eBay sales, and so on. Like expenses, different sources could be different periods such as daily, weekly, monthly, quarterly and annually. Periods should be easy for a user to pick common presets (for example weekly, monthly) but the system should also allow flexible situations such as a Klarna pay-in-3 arrangement where a fixed amount happens after a period defined by a start and end date at X amount for Y weeks."

**Programme context**: Epic E3 (Discover and categorise). Parent slice ID E3-R1. Depends on epic E2 (statement import) for imported Monzo transaction history. **In this slice**: detection of recurring income and recurring expense lines from imported transactions, cadence inference, fixed versus variable classification, recurring-pattern suggestion presentation, and history coverage labelling. **Out of this slice**: confirming, merging, splitting or rejecting suggestions (E3-R2), assigning budget categories or bank pots (E3-R2), remembering corrections on re-upload (E3-R3), one-off categorisation (E3-R4), and all budgeting, forecast and reporting outputs (epics E4 and E5).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See the recurring lines in my account (Priority: P1)

A Monzo customer uploads three months of statements and expects the app to read the account and tell them which money movements repeat: the monthly salary credit, the weekly shop, the monthly streaming subscription, the annual insurance payment, and the fortnightly savings transfer. The suggestions describe each line in plain language, so the user recognises their own finances without reading a report.

**Why this priority**: Discovery is the entry point to the whole Discover and categorise epic. Without a list of recurring lines that the user recognises, nothing downstream (confirming, categorising, planning) can happen. This is the minimum viable slice that delivers value on its own.

**Independent Test**: Import a statement set containing a known mix of recurring income and recurring expenses, run detection, and verify the user sees a suggestion for each recurring line, labelled with its direction (money in or money out), its cadence, whether the amount is fixed or variable, and the history window used.

**Acceptance Scenarios**:

1. **Given** the user has imported a statement set covering at least three months, **When** detection runs, **Then** the user sees a suggested recurring line for each recurring money movement found, **Then** each suggestion states whether it is money in or money out, **Then** each suggestion names the counterparty and shows the typical or fixed amount.
2. **Given** the user's account contains both a regular salary credit and smaller irregular credits such as bank interest or marketplace sales, **When** detection runs, **Then** each of these is offered as a separate suggested recurring income line, **Then** the app does not collapse them into a single "income" line, and **Then** the user can see each source separately.
3. **Given** the user's account contains expenses on different cycles such as daily, weekly, monthly, quarterly and annual, **When** detection runs, **Then** each expense is suggested with the cadence that matches its observed cycle, **Then** the user is not forced onto a single common cycle.
4. **Given** a detected recurring line, **When** the user views it, **Then** the app states the history window used to detect it, **Then** the app states any coverage gap in that history, and **Then** the app makes clear whether the line is a suggestion awaiting the user's decision.

---

### User Story 2 - Understand the rhythm of each recurring line (Priority: P2)

The user wants to know how often each recurring line repeats and how predictable its amount is, because that is what determines whether they can plan around it. Some lines repeat on a clock (rent on the 1st, salary on the 28th), some repeat on a cycle (a fortnightly shop), and some repeat in amount but not in date (groceries of varying size).

**Why this priority**: Cadence and fixed-versus-variable are what make the difference between a usable plan and a false promise. A line described only as "recurring" cannot be budgeted. This slice exists to make each suggestion precise enough to be planned against.

**Independent Test**: Import statements containing one fixed-amount monthly line, one fortnightly line, and one variable-amount line with irregular dates, and verify each suggestion reports the correct cadence, the correct fixed or variable classification, and the dates or amount spread that supports that claim.

**Acceptance Scenarios**:

1. **Given** a recurring line whose amount and interval are both stable, **When** the user views the suggestion, **Then** it is described as a fixed amount on the detected cycle, **Then** the amount shown is the observed amount, and **Then** the typical dates within the history window are shown.
2. **Given** a recurring line that repeats every two weeks, **When** the user views the suggestion, **Then** the cadence shown is fortnightly, not fortnight-or-monthly ambiguity, **Then** the number of occurrences in the history window is shown, and **Then** the app does not present it as a monthly line.
3. **Given** a recurring line whose amount varies from occurrence to occurrence (for example groceries), **When** the user views the suggestion, **Then** it is described as variable, **Then** the app shows the typical amount and the range or spread across the history window, and **Then** it shows the dates on which it occurred so the user can judge the irregularity.
4. **Given** a recurring line whose dates are irregular but whose amount is stable, **When** the user views the suggestion, **Then** the app distinguishes the irregular timing from the stable amount rather than labelling the line as variable-amount.
5. **Given** a recurring line detected from a history window shorter than three months, **When** the user views the suggestion, **Then** the app states which period was actually used and **Then** the app states that confidence is reduced compared with a full three-month window.

---

### User Story 3 - Recognise an arrangement that does not fit a simple cycle (Priority: P3)

The user has a payment arrangement that no preset cycle describes, such as a pay-in-three scheme where a fixed amount is charged three times at fortnightly intervals within a fixed purchase window, or a fixed number of instalments over a stated number of weeks between a start date and an end date. The app must be able to describe this rather than force it into "monthly" or drop it as a one-off.

**Why this priority**: Flexible arrangements are common in real life and the product must not mislabel them, but they are a smaller population than the standard cycles. This story guards against a detection design that only understands presets.

**Independent Test**: Import statements showing a fixed amount charged at fortnightly intervals across a bounded period that does not continue indefinitely, and verify the app describes it as a bounded, finite arrangement with the amount, the number of occurrences and the period covered, rather than as an open-ended fortnightly line or a one-off.

**Acceptance Scenarios**:

1. **Given** a fixed amount recurring at a fixed interval within a bounded period that has ended, **When** detection runs, **Then** the app offers it as a bounded recurring arrangement, **Then** it states the amount, the interval, the number of occurrences and the start and end dates covered, and **Then** it does not imply the arrangement will continue beyond that period.
2. **Given** a pay-in-three style arrangement, **When** the user views the suggestion, **Then** the app shows the three instalments and their dates, **Then** the app shows the total charged, and **Then** the app does not label the arrangement as a one-off purchase.
3. **Given** a bounded arrangement that has ended, **When** the app presents it alongside open-ended recurring lines, **Then** the app keeps it visibly distinct from lines that continue.

---

### User Story 4 - Know what the app could not work out (Priority: P4)

The user trusts the suggestions, so the app must be honest where the evidence is thin. A payment that occurs once a year may not be detectable from three months of history, and a genuine one-off purchase may look like the start of a pattern.

**Why this priority**: Overclaiming detection destroys trust faster than detecting less. The product specification explicitly requires that detection limits are disclosed and that genuine one-offs are not forecast. This story protects that trust.

**Independent Test**: Import a statement set where an annual payment occurs once, and a set where a single large purchase occurs, and verify the app either omits these from suggestions or presents them with an explicit low-confidence or insufficient-evidence label rather than asserting a recurrence.

**Acceptance Scenarios**:

1. **Given** the history contains only one occurrence of a payment, **When** detection runs, **Then** the app does not assert that this payment recurs, **Then** if the app shows it at all it is labelled as insufficient evidence or possible one-off, and **Then** the app does not assign a future expectation to it.
2. **Given** the user's uploaded history is shorter than three months, **When** detection runs, **Then** the app states that fewer months are available, **Then** the app does not claim a complete list of recurring lines, and **Then** the app tells the user that uploading more history improves suggestions.
3. **Given** the app could not determine the pattern behind a group of transactions, **When** detection runs, **Then** those transactions are left visible to the user rather than silently discarded, **Then** the app does not force them into a pattern it cannot support.

---

### Edge Cases

- **Multiple income sources**: a user with a monthly wage, fortnightly bank interest, occasional marketplace sales and an irregular freelance invoice receives separate suggestions per source; the app never presents income as a single combined amount, and a source with only one or two occurrences is not asserted to recur.
- **Income with no fixed cycle**: self-employment receipts with widely varying dates and amounts are shown as a distinct source with its own history and spread, not forced into a preset cycle.
- **Same counterparty, different cycles**: a user pays one provider weekly for a service and the same provider monthly for a different service; suggestions are separated by cycle rather than merged into one line.
- **Same counterparty, same cycle, different amounts**: two monthly payments to the same payee with different amounts are distinguished rather than merged into a single average.
- **Amount changes mid-history**: a subscription that changes price partway through the window is flagged as a change rather than averaged silently across the whole window.
- **Occurrences drifting by a day**: a payment made on the 30th and then on the 1st of the next month is recognised as the same monthly line rather than as two separate patterns.
- **Weekly line recorded as fortnightly in the file**: a line observed only every two weeks is reported as fortnightly, with the occurrence count shown so the user can spot a mistake.
- **Quarterly and annual lines from a three-month window**: a quarterly or annual payment may not be detectable from three months; the app states the evidence it has rather than asserting a cadence it cannot support.
- **A line that stopped**: a recurring line that occurred several times and then ceased is shown as ending, with its last occurrence date, rather than implying it continues.
- **A line that started recently**: a payment that began only a month ago is shown with the shorter history used and a note that the pattern is not yet established.
- **Duplicate transactions in history**: the same transaction present twice in imported history is counted once when measuring cadence, amount and occurrence counts.
- **Very many transactions in one window**: detection completes and the suggestion list remains navigable rather than rendering every occurrence as a separate item.
- **Every transaction looks recurring**: the app still distinguishes one-off purchases from genuine repetition, and does not present the whole statement as recurring lines.
- **Zero-credit months**: a month with no income does not break a monthly income line; the missing month is reported as a coverage gap rather than treated as a change of cycle.
- **Same-day multiple amounts to one payee**: two payments to the same counterparty on the same day for different purposes are kept separate if their amounts differ, and are shown separately.
- **Bounded arrangement inside an otherwise open-ended pattern**: a pay-in-three scheme for one purchase does not turn a weekly subscription into a bounded line.
- **Negative and positive amounts on the same day**: a refund that reverses an earlier recurring charge is not counted as evidence of a new recurring line.

## Requirements *(mandatory)*

### Functional Requirements

**Scope and symmetry**

- **FR-001**: The system MUST apply the same detection approach to incoming money and outgoing money, treating both as candidate recurring lines distinguished by direction.
- **FR-002**: The system MUST NOT assume a single income source, a single income amount, or a fixed payday; each recurring income source MUST be detected and presented separately.
- **FR-003**: The system MUST NOT present multiple recurring income sources as one combined income figure; a suggested income line MUST correspond to one identifiable source of incoming money.
- **FR-004**: The system MUST support multiple recurring expense lines, each with its own cycle, amount behaviour and counterparty.

**Cadence and amount classification**

- **FR-005**: The system MUST infer a cadence for each detected recurring line from the spacing of its occurrences, and MUST support at least: daily, weekly, fortnightly, monthly, quarterly, annually, and irregular (no stable spacing).
- **FR-006**: The system MUST distinguish recurrence (whether the line repeats) from whether its dates are fixed and whether its amount is fixed; each detected line MUST be classified on both dimensions independently.
- **FR-007**: A recurring line whose amount is stable MUST be classified as fixed-amount and MUST show the observed amount.
- **FR-008**: A recurring line whose amount varies between occurrences MUST be classified as variable-amount and MUST show a typical amount together with the observed spread across the history window used.
- **FR-009**: A recurring line whose amounts are stable but whose dates vary irregularly MUST be classified as fixed-amount with irregular timing, and MUST NOT be labelled variable-amount.
- **FR-010**: The system MUST support at least one cadence beyond the fixed calendar cycles for arrangements where the same amount recurs a stated number of times over a bounded period at a stated interval, such as a pay-in-three arrangement, and MUST represent such a line with its amount, interval, occurrence count and start and end dates covered.
- **FR-011**: A bounded arrangement whose period has ended MUST be presented as bounded and MUST NOT imply continuation beyond the stated end date.
- **FR-012**: The system MUST NOT present a bounded arrangement as a one-off purchase, and MUST NOT present a genuine one-off purchase as a recurring line.

**Evidence, coverage and confidence**

- **FR-013**: Automatic detection of recurring lines MUST require at least three months of statement history before the app presents its results as a reliable set of recurring lines.
- **FR-014**: When fewer than three months of history are available, the system MUST present only what the available history supports, MUST state the period actually used, and MUST tell the user that uploading more history improves suggestions; the system MUST NOT claim a complete list of recurring lines.
- **FR-015**: Each suggestion MUST state the history window used to derive it and MUST state any coverage gap within that window, including months in which the line did not occur.
- **FR-016**: A group of transactions for which the system cannot establish a repeating pattern MUST remain visible to the user rather than being silently discarded or forced into an unsupported pattern.
- **FR-017**: The system MUST NOT assign a future expectation, forecast or amount to a line whose evidence is a single occurrence; such a line MUST be labelled as insufficient evidence or possible one-off if shown at all.
- **FR-018**: The system MUST NOT present a genuine one-off purchase as recurring, and MUST distinguish one-off purchases from recurring lines in the suggestion list.
- **FR-019**: The system MUST use each imported transaction at most once when measuring occurrence counts, spacing and amounts, so that a transaction duplicated across uploads does not distort a line's cadence or frequency.
- **FR-020**: Where a line's amount changes partway through the history window, the system MUST indicate the change rather than presenting a single blended figure as if it were stable.
- **FR-021**: Where a line ceased to recur, the system MUST indicate that it ended and MUST show its last occurrence date rather than implying it continues.
- **FR-022**: Where a line began partway through the history window, the system MUST use and state the shorter period actually covered by that line.
- **FR-023**: A source transaction identifier present on only some transactions MUST NOT cause those transactions to be treated as unrelated to the line they belong to; the system MUST use an amount and counterparty based comparison as well as identifier comparison when grouping transactions into a line.

**Presentation of suggestions**

- **FR-024**: The system MUST present detected lines as suggestions that are visibly distinct from anything the user has already confirmed.
- **FR-025**: Each suggested income line MUST show its source description, cadence, amount behaviour, the history window used and any coverage gap.
- **FR-026**: Each suggested expense line MUST show its counterparty, cadence, amount behaviour, the history window used and any coverage gap.
- **FR-027**: The system MUST NOT infer, assign or display a budget category, bank pot or tag for any suggested line in this slice; categorisation is a separate later capability.
- **FR-028**: The system MUST NOT remove, reject or alter any imported transaction as a result of detection; detection MUST be read-only with respect to imported transactions.
- **FR-029**: The system MUST NOT create, store or imply any live bank balance, and MUST NOT treat a detected line as money already received or already committed.
- **FR-030**: The system MUST disclose, for each suggested line, that it is an unconfirmed suggestion awaiting the user's decision.
- **FR-031**: The system MUST present the suggestion list in a form the user can navigate and act on without reading the underlying transactions, and MUST remain usable when a large number of lines are suggested.
- **FR-032**: The system MUST be able to re-run detection over an updated set of imported transactions without changing what the user has already confirmed elsewhere in the product.

**User-led identification with short history**

- **FR-033**: The system MUST allow the user to identify a recurring line themselves when the available history is too short for reliable automatic detection, and MUST record it on the same terms as an automatically detected line, including cadence, amount behaviour and history window.
- **FR-034**: A user-identified line MUST be visibly distinguished from an automatically detected suggestion so the user knows how it was established.
- **FR-035**: The system MUST support the user correcting the cadence or amount behaviour of a detected line so that the stored line reflects the user's judgement.

### Key Entities

- **Recurring line**: a single repeating money movement suggested from imported transactions. Attributes: direction (incoming or outgoing), counterparty or source description, cadence, amount behaviour (fixed or variable), fixed amount or typical amount with observed spread, occurrence count, first and last occurrence dates, the history window used, coverage gaps, evidence strength, and whether it was detected automatically or identified by the user.
- **Occurrence**: one imported transaction belonging to a recurring line. Attributes: the transaction date, the amount, and the direction of the movement.
- **Cadence**: the interval between occurrences of a recurring line. Supported values: daily, weekly, fortnightly, monthly, quarterly, annually, irregular, and bounded arrangement (a stated interval for a stated number of occurrences within a stated start and end period).
- **History window**: the period of imported history that was examined to detect a line, together with any gaps in coverage within that period.
- **Direction**: whether money entered or left the account. Every recurring line has exactly one direction.
- **Counterparty or source**: the payee, merchant, description or origin that identifies the counterparty or income source for a line.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: For a statement set containing at least three months of history, the system identifies at least 95% of deliberately seeded recurring lines across daily, weekly, fortnightly, monthly, quarterly and annual cycles, with no false positive recurring line arising from a seeded genuine one-off.
- **SC-002**: For a statement set containing at least three months of history, the system proposes no recurring line derived from fewer than two observed occurrences.
- **SC-003**: The system reports the correct cadence for at least 95% of the recurring lines it identifies when each line is planted at a known cycle, including lines whose occurrences drift by a day near a month boundary.
- **SC-004**: The system classifies the amount behaviour (fixed or variable) correctly for at least 95% of identified lines, and never reports a line with a stable amount as variable.
- **SC-005**: Every suggested line displays the history window it was derived from and any coverage gap within that window, for 100% of suggestions shown.
- **SC-006**: Every suggested line is visibly marked as an unconfirmed suggestion awaiting the user's decision, for 100% of suggestions shown.
- **SC-007**: The system classifies a bounded pay-in-three style arrangement as a bounded recurring arrangement with the correct amount, interval, occurrence count and start and end dates in at least 95% of seeded cases, and never presents such an arrangement as a one-off.
- **SC-008**: A user with at least three months of history reaches a complete list of suggested recurring lines, including every source of recurring income, within 2 minutes of the detection results appearing, without opening the underlying transactions.
- **SC-009**: A user with less than three months of history is never shown a claim of a complete recurring list, and is shown guidance to upload more history, in 100% of runs.
- **SC-010**: Re-running detection over an updated transaction set does not alter any previously confirmed user decision, in 100% of runs.
- **SC-011**: A transaction that appears in two overlapping statement uploads is counted once towards occurrence counts, spacing and amounts, in 100% of runs.
- **SC-012**: Detection over a statement set of 10,000 imported transactions completes within 60 seconds on a typical self-hosted laptop, and the suggestion list remains navigable.

## Assumptions

- The user has imported transactions from the statement import capability (epic E2) before detection runs; this slice consumes imported transactions and does not itself parse statement files.
- Imported transactions already have a single account association, a currency of GBP, a direction, a date, an amount, a counterparty or name, and a source transaction identifier where the statement provided one.
- Detection runs over the transactions currently stored for the user. Users may upload more history later and re-run detection.
- Amounts are compared in GBP with no currency conversion, consistent with the v1 single-currency constraint.
- A "line" groups transactions that recur at the same counterparty or source with a consistent direction; the grouping evidence and thresholds are an implementation decision for the planning phase, subject to the accuracy criteria above.
- Cadence presets offered in the user interface are daily, weekly, fortnightly, monthly, quarterly, annually and irregular, plus a bounded arrangement form. The exact set and wording of interface labels is an implementation decision, provided all values in FR-005 and FR-010 are reachable.
- This slice produces suggestions only. The user acts on them in the later slice (E3-R2) where they are confirmed, merged, split, rejected and assigned to budget categories and bank pots.
- "Typical amount" for a variable line means the central value of the observed amounts across the history window used. The precise definition and any rounding or tie-breaking rules are decided in the planning phase and MUST be documented there, consistent with the requirement to define under/over, gaps, rounding and ties explicitly.
- Partial months within the history window are normalised rather than treated as zero activity; the normalisation rule is an implementation decision for the planning phase.
- Detection is advisory only. It never moves money, never establishes a live bank balance, and never writes a confirmed plan.
- Users can be self-employed with irregular receipts, can hold multiple income sources, and can hold recurring expense lines on any of the supported cycles.
- Users may want to describe a bounded arrangement themselves even when the app could not detect it; the manual identification path in FR-033 covers this.
