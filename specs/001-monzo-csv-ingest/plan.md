# Implementation Plan: Monzo CSV ingest

**Branch**: `001-monzo-csv-ingest` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Note**: This template is filled in by the `/speckit-plan` command; its definition describes the execution workflow.

## Summary

Deliver trustworthy Monzo CSV ingest for a single account per user: multi-file upload sessions, strict layout validation, normalised transaction persistence, de-duplication (including ambiguity warnings on fallback matches), clear per-session and per-file outcomes, and no retention of raw CSV bytes. Parsing and validation stay in `Potsure.Statements`; orchestration, persistence, and UI in `Potsure.Infrastructure` and `Potsure.Web`. The codebase already has a single-file pipeline; this slice closes gaps against [spec.md](./spec.md) (session batching, account rules, limits, ambiguity dedupe, outcome contract).

## Technical Context

**Language/Version**: C# / .NET 10.0 (SDK pinned in `global.json`)

**Primary Dependencies**: Blazor Web App (`Potsure.Web`), Aspire AppHost, `CsvHelper`, EF Core document persistence (`Potsure.Data` / `Potsure.Infrastructure`), BlazorBlueprint UI

**Storage**: Per-owner encrypted user-state document (transactions, uploads, Monzo association); no raw CSV persistence after parse (FR-012)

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
| III. Maintainability | Parsing in `Potsure.Statements`; orchestration in `Potsure.Infrastructure`; UI in `Potsure.Web` | Structure unchanged; session type added in Infrastructure/Data only |
| IV. Security & Privacy | Untrusted uploads validated; no raw statements in logs; minimum retention | Temp files deleted; limits enforced; account conflict blocks import |
| V. Documentation | XML on public APIs; specs and contracts updated | Contracts in `specs/001-monzo-csv-ingest/contracts/` |
| VI. Transparency | Spec-driven slice E2-R1 | Traceable to product FR-1 to FR-5 |
| Product: Banking | One Monzo account; Monzo CSV only | FR-010, FR-002 enforced in design |
| Aspire | Consume integrated resources via DI | No change to AppHost for this slice unless blob store required for streaming only (prefer in-memory/stream) |

**Post-design re-check**: Aligned once [tasks.md](./tasks.md) includes constitution-mandated Playwright import E2E (T044) and SC-005 verification (T045). Complexity Tracking table remains empty.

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
│   ├── Entities/                 # StatementUpload, Transaction, MonzoAccountAssociation (+ session)
│   └── Documents/                # UserStateDocument graph
└── Potsure.Web/
    └── Features/Import/          # ImportWizard UI, multi-file selection, outcome display

tests/
├── Potsure.Statements.Tests/     # Golden CSV + unit tests
├── Potsure.Infrastructure.Tests/ # Import session, dedupe, rollback, association
└── Potsure.Web.Tests/            # Optional HTTP smoke for /import (if added in tasks)
```

**Structure Decision**: Use existing bounded contexts (CONVENTIONS.md). Add `StatementImportSession` entity and refactor `StatementImportService` into session-aware orchestration without moving parsing out of `Potsure.Statements`.

## Implementation alignment (gap summary)

| Spec area | Current state | Planned change |
|-----------|---------------|----------------|
| Multi-file session | Wizard keeps last file only | Session orchestrator + ordered file loop |
| Account confirmation | Required when fingerprint absent | Auto-establish on first success (research.md) |
| Fallback dedupe ambiguity | Not detected | Query multiple candidates; warn and import |
| Fallback key | Description-biased | Align with date + amount + `Name` per FR-005 |
| File/row limits | Size only at web layer | Enforce row cap in Statements or Import preflight |
| Outcome contract | Single-file summary | `StatementImportSessionResult` per contracts |
| Per-file rollback on crash | Partial reload | Explicit rollback status per FR-013 |

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| (none) | | |