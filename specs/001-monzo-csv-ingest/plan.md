# Implementation Plan: Monzo CSV ingest

**Branch**: `001-monzo-csv-ingest` | **Date**: 2026-12-30 | **Spec**: [spec.md](./spec.md)

**Note**: This template is filled in by the `/speckit-plan` command; its definition describes the execution workflow.

## Summary

Deliver trustworthy Monzo CSV ingest for a single account per user: multi-file one-shot upload runs, strict layout validation, normalised **transaction** persistence and account association only (FR-012), de-duplication (including ambiguity warnings on fallback matches), and an **ephemeral** import outcome (four session metrics, per-file sections, reason grouping with expandable row lines). Parsing and validation stay in `Potsure.Statements`; orchestration in `Potsure.Infrastructure`; outcome display in `Potsure.Web`. Post-clarification (Session 2026-12-30), design removes persisted import-session/upload outcome metadata; implementation may still carry earlier session entities until refactored (see gap table).

## Technical Context

**Language/Version**: C# / .NET 10.0 (SDK pinned in `global.json`)

**Primary Dependencies**: Blazor Web App (`Potsure.Web`), Aspire AppHost, `CsvHelper`, EF Core document persistence (`Potsure.Data` / `Potsure.Infrastructure`), BlazorBlueprint UI

**Storage**: Per-owner encrypted user-state document (`Transaction`, `MonzoAccountAssociation`); import run outcomes and batch metadata are ephemeral (FR-012); no raw CSV persistence after parse

**Testing**: xUnit v3 + Microsoft Testing Platform; golden CSV fixtures in `Potsure.Statements.Tests`; Infrastructure integration tests; Playwright E2E for import journey (constitution II)

**Target Platform**: ASP.NET Core web host via Aspire; local-only mode preserved (constitution IV)

**Performance Goals**: Typical single-month file (&lt;500 rows) perceived as immediate (SC-005: under 30 seconds end-to-end in moderated tests)

**Constraints**: 10 MiB max file size; 50 000 max data rows per file (see [research.md](./research.md)); GBP-only rows; one Monzo account per user; UK English user-facing messages; no em dash in prose

**Scale/Scope**: Single-user document store per owner key; multi-year CSV batches in one session; no live bank connectivity

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Requirement | Plan compliance |
|-----------|-------------|-----------------|
| I. Code Quality | DI, async + `CancellationToken`, analyzers, format gate | Import orchestrator remains injected service; parser APIs async; no new warnings |
| II. Testing | Golden parsing tests; behaviour tests with explicit expectations; Playwright (C#) E2E for key journeys including import | Golden and Infrastructure tests per [quickstart.md](./quickstart.md); Playwright `/import` journey in [tasks.md](./tasks.md) T044; SC-005 timing guard in T045 |
| III. Maintainability | Parsing in `Potsure.Statements`; orchestration in `Potsure.Infrastructure`; UI in `Potsure.Web` | Structure unchanged; run-scoped orchestration and outcome DTOs in Infrastructure only |
| IV. Security & Privacy | Untrusted uploads validated; no raw statements in logs; minimum retention | Temp files deleted; limits enforced; account conflict blocks import; outcome detail not stored post-run (FR-012) |
| V. Documentation | XML on public APIs; specs and contracts updated | Contracts in `specs/001-monzo-csv-ingest/contracts/` |
| VI. Transparency | Spec-driven slice E2-R1 | Traceable to product FR-1 to FR-5 |
| Product: Banking | One Monzo account; Monzo CSV only | FR-010, FR-002 enforced in design |
| Aspire | Consume integrated resources via DI | No change to AppHost for this slice unless blob store required for streaming only (prefer in-memory/stream) |

**Post-design re-check**: Aligned with Session 2026-12-30 spec (ephemeral outcome, FR-012). Follow-up implementation tasks should remove persisted import-session/upload outcome metadata and align UI with grouped contract. Playwright import E2E (T044) and SC-005 (T045) remain constitution gates. Complexity Tracking table remains empty.

## Project Structure

### Documentation (this feature)

```text
specs/001-monzo-csv-ingest/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   ├── monzo-csv-layout.md
│   └── statement-import-outcome.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/
├── Potsure.Statements/           # MonzoCsvParser, validators, dedupe, account layout checks
├── Potsure.Infrastructure/
│   └── Features/Import/          # StatementImportService → session orchestrator
├── Potsure.Data/
│   ├── Entities/                 # Transaction, MonzoAccountAssociation (durable); no persisted import session
│   └── Documents/                # UserStateDocument graph
└── Potsure.Web/
    └── Features/Import/          # ImportWizard UI, multi-file selection, outcome display

tests/
├── Potsure.Statements.Tests/     # Golden CSV + unit tests
├── Potsure.Infrastructure.Tests/ # Import session, dedupe, rollback, association
└── Potsure.Web.Tests/            # Optional HTTP smoke for /import (if added in tasks)
```

**Structure Decision**: Use existing bounded contexts (CONVENTIONS.md). Refactor `StatementImportService` into run-scoped multi-file orchestration that returns ephemeral `StatementImportSessionResult` to the UI without persisting session/upload outcome metadata (FR-012). Parsing remains in `Potsure.Statements`.

## Implementation alignment (gap summary)

| Spec area | Current state (branch) | Target per clarified spec |
|-----------|------------------------|---------------------------|
| Multi-file run | Implemented via `ImportSessionAsync` | Keep ordered loop; stop persisting session/upload roll-ups and outcome JSON |
| FR-012 persistence | `StatementImportSession`, `StatementUpload`, `SkippedReasonsJson`, `OutcomeSummaryJson` persisted | Durable: transactions + association only; refactor tests off reload assertions |
| Outcome UX | Flat/summary fields | Four header metrics; per-file four metrics; reason groups + expanded row lines (contracts) |
| Session-wide messages | Some file text duplicated | File/row text only under file; session `Messages` whole-run only (FR-007) |
| Account confirmation | Largely aligned | Auto-establish on first success when fingerprint absent |
| Fallback dedupe ambiguity | Implemented | Keep; assert via returned DTO not stored upload rows |
| File/row limits | 10 MiB + 50k rows | Aligned (FR-009) |
| Per-file rollback on crash | Rollback via upload entity | Keep behaviour; track run-scoped inserts without durable upload audit trail |
| Export snapshot | May map session/upload fields (T039) | Export must not depend on persisted import history (FR-012) |

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| (none) | | |