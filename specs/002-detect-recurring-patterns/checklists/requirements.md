# Specification Quality Checklist: Detect recurring patterns

**Purpose**: Validate specification completeness and quality before proceeding to planning
**Created**: 2026-12-31
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] No implementation details (languages, frameworks, APIs)
- [x] Focused on user value and business needs
- [x] Written for non-technical stakeholders
- [x] All mandatory sections completed

## Requirement Completeness

- [x] No [NEEDS CLARIFICATION] markers remain
- [x] Requirements are testable and unambiguous
- [x] Success criteria are measurable
- [x] Success criteria are technology-agnostic (no implementation details)
- [x] All acceptance scenarios are defined
- [x] Edge cases are identified
- [x] Scope is clearly bounded
- [x] Dependencies and assumptions identified

## Feature Readiness

- [x] All functional requirements have clear acceptance criteria
- [x] User scenarios cover primary flows
- [x] Feature meets measurable outcomes defined in Success Criteria
- [x] No implementation details leak into specification

## Notes

- Validation pass (iteration 1): spec aligned with product specification FR-6 to FR-8 and E3-R1 scope boundary. Confirming, merging, splitting, rejecting and categorisation (E3-R2), remembered corrections (E3-R3) and one-off categorisation (E3-R4) are explicitly out of scope.
- Symmetry requirement: income and expense lines are detected by the same approach, per the parent roadmap E3-R1 intent and the user emphasis that income may come from several sources.
- Bounded arrangements (for example pay-in-three) are captured by FR-010 to FR-012 and FR-034; a recurring line is not forced into a preset cycle when it does not fit one.
- Detection is read-only against imported transactions (FR-028) and creates no confirmed plan state (FR-032), which keeps the slice independently shippable.
- Parent programme link: `specs/discover-categorise/roadmap.md` E3-R1.
- Validation pass (iteration 2, after clarification): five clarifications integrated into the spec (candidate transaction eligibility, manual line recording, detection observability, re-run behaviour, coverage gap kinds). The clarifications add FR-036 to FR-050, SC-013 to SC-017, two new acceptance scenarios, and a `## Clarifications` section. No checklist item changed state.
- Validation pass (iteration 3, after date-scope clarification): six further clarifications integrated covering date handling, calendar anchoring, timezone basis, presentation wording and gap handling. The clarifications add FR-051 to FR-055, SC-018 to SC-021, four new edge cases and four new assumptions. Date entry is never required of the user (FR-053); monthly cadence uses calendar-month anchoring with tolerant drift (FR-051); statement dates carry no timezone (FR-052); history windows and gaps are reported in relative wording (FR-054); gaps are inferred and reported automatically without a prompt (FR-055). No checklist item changed state.
- Validation pass (iteration 4, after income-scope clarification): five clarifications integrated, all scoped to recurring income. The clarifications add FR-056 to FR-060, SC-022 to SC-026, one new Key Entity (Income source), three new acceptance scenarios, two new edge cases and two new assumptions. Irregular income is presented with an irregular cadence, a typical amount, a spread and occurrence dates rather than being forced into a preset cycle (FR-056); ad-hoc income can be recorded by the user as a user-identified irregular income source (FR-057); a varying income amount is labelled an estimate rather than an expected receipt (FR-058); an income source needs at least two observed receipts before it is proposed as recurring (FR-059); and the app states that annual or quarterly income cannot be confirmed from a short history window and points towards multi-year history (FR-060). No checklist item changed state.
- Validation pass (iteration 5, after detection-rule clarification): five further clarifications integrated, covering grouping conflicts, canonical terminology, accessibility, bounded-arrangement detection and the history window examined. The clarifications add FR-061 to FR-069, SC-027 to SC-034, one new Key Entity (Grouping key) and one new Key Entity (Provider marker), four new acceptance scenarios, two new edge cases and three new assumptions. Transactions from one counterparty at different amounts are presented as separate lines rather than one blended line (FR-061); "typical amount" labelled an estimate is the single canonical term for a varying line's representative figure (FR-062); the suggestion list meets the same accessibility standard as the rest of the app (FR-063, FR-064); a bounded arrangement is identified by a recognised provider keyword in the transaction description, such as "Klarna", with inference from a run that stops as a fallback and the keyword taking precedence (FR-065 to FR-067); and detection examines all imported history while presenting the most recent three months as the standard window (FR-068, FR-069). No checklist item changed state.
- Validation pass (iteration 6, scope alignment for E3-R1): five clarifications integrated to bring the slice back inside the parent roadmap scope boundary for E3-R1 (In: FR-6 to FR-8). Confirmed and rejected state is removed from this slice and belongs to E3-R2 (FR-024, FR-030, FR-047, SC-006, SC-010, SC-016); user identification by hand is retained as detection-adjacent but stripped of confirmation semantics (FR-033 to FR-035, FR-039 to FR-041, FR-057, SC-013, SC-014, SC-023); re-running detection replaces the suggestion list with no preserved earlier run and no change count (FR-046 to FR-048, SC-016), which moves the remembering of corrections on re-upload to E3-R3; the typical amount and observed spread for a varying line are measured over the most recent three months of imported history (FR-008, FR-056, FR-058, SC-024, SC-028); and the detected cycle forms part of the grouping key so the same counterparty at the same amount on different cycles yields separate lines (FR-070, SC-035). Three earlier-session answers are marked superseded or amended rather than deleted, so the audit trail is preserved. The clarifications add FR-070 and SC-035, one new acceptance scenario, one new edge-case clause and one new assumption. No checklist item changed state.
