# Research: Monzo CSV ingest

**Feature**: `001-monzo-csv-ingest` | **Date**: 2026-12-30 (aligned with spec Session 2026-12-30)

## Monzo CSV column layout (v1)

**Decision**: Accept exports whose header row includes at least `Date`, `Type`, `Name`, `Amount`, and `Currency` (ordinal case-sensitive match on header names). Map optional columns `Time`, `Transaction ID`, `Description`, `Money Out`, and `Money In` when present. Reject files missing any required header before row import; name missing headers in the per-file rejection message (FR-002).

**Rationale**: Matches validated golden fixtures under `tests/Potsure.Statements.Tests/Fixtures/` and the existing `MonzoCsvParser` / `MonzoAccountValidator` implementation. Additional Monzo columns (Emoji, Category, Notes, and similar) are ignored rather than required.

**Alternatives considered**:

- Strict full-header equality against a single canonical export: rejected because Monzo adds optional columns and v1 only needs transaction fields from FR-003.
- Fuzzy header matching without user-visible mapping: rejected; the product requires clear rejection of non-Monzo layouts (FR-002).

## CSV parsing library

**Decision**: Continue using `CsvHelper` via `CsvReader` with invariant culture for amounts, `dd/MM/yyyy` dates, optional `HH:mm:ss` times, row numbers for errors, and non-GBP rejection at parse time.

**Rationale**: Already central to `Potsure.Statements`; constitution and product spec call for a maintained CSV library and explicit handling of delimiters, quoting, and money.

**Alternatives considered**: Hand-rolled parsing (rejected: higher bug risk on quoted fields).

## Account association without file identity

**Decision**: When the export provides no account fingerprint column (current Monzo CSV reality), accept the file after layout and row validation without a separate confirmation step. On the user's first successful import in v1, persist a `MonzoAccountAssociation` linked to the profile. Subsequent imports proceed when fingerprints are absent. When a future export or metadata exposes a fingerprint that conflicts with the stored value, block the entire file (FR-010).

**Rationale**: Spec clarifications (2026-12-29) override the earlier confirmation UX in `MonzoAccountValidator` / `ImportWizard` for identity-absent files.

**Alternatives considered**: Mandatory first-import confirmation (rejected: contradicts spec). User override on conflict (rejected: FR-010).

## Multi-file import (ephemeral run)

**Decision**: Treat a wizard run as a **one-shot import run** in memory only: ordered file jobs, per-file outcomes, and session roll-ups exist for the duration of `ImportSessionAsync` (or equivalent) and in the UI until the user leaves the flow. Process files in the order the user selected. Layout failure or whole-file rejection on one file does not block others (FR-002, FR-009, FR-013). Do **not** persist import-session records, batch file lists, count roll-ups, grouped summaries, or row-level outcome messages after the run completes (FR-012).

**Rationale**: Spec Session 2026-12-30: durable artefacts are accepted `Transaction` rows and `MonzoAccountAssociation` only. Current `ImportWizard` must retain multi-file selection and show ephemeral outcome detail matching FR-007 and FR-008.

**Alternatives considered**:

- Persisted `StatementImportSession` / `StatementUpload` aggregates with outcome JSON for later replay (rejected: contradicts FR-012). Re-import history or resume (explicitly out of slice scope).

## Per-file transactional boundaries

**Decision**: Commit each successfully completed file in one unit of work. Track transaction IDs (or entity keys) accepted for the **current file** during the run so unexpected failure mid-file can delete only those inserts (FR-013). Row-level validation failures are normal completion, not rollback triggers. Completed sibling files in the same run remain committed.

**Rationale**: Aligns with `UserStateExecutionStrategy` usage in `StatementImportService` and spec edge cases without requiring durable upload metadata entities.

**Alternatives considered**: Session-wide single transaction (rejected: one bad file would undo valid siblings). Persisting upload rows solely for rollback audit (rejected: FR-012).

## De-duplication rules

**Decision**:

1. Primary key: Monzo `Transaction ID` when non-empty (trimmed, ordinal).
2. Within one file, duplicate IDs: keep first row in file order; skip later rows with stated duplicate reason (FR-005).
3. Across files in a run, process in user order; earlier stored or in-run row wins; duplicate row message under the later file names the earlier **file name** in that run when applicable.
4. Fallback when ID absent: match stored rows on `TransactionDate`, `Amount`, and normalised payee (`Name` field per spec).
5. Exactly one stored candidate: skip as duplicate. Zero candidates: import. Multiple candidates: import as new, emit **ambiguity warning** (not failed row, not duplicate count).

**Rationale**: FR-005 and clarifications; ambiguity must not auto-merge.

**Alternatives considered**: Auto-pick newest or first candidate on ambiguity (rejected). Using only description for fallback (rejected: spec names payee/name).

## v1 file size and row limits

**Decision**:

- Maximum file size: **10 MiB** (aligned with `UserInputSanitizer.MaxUploadBytes`).
- Maximum data rows per file: **50 000** (excluding header). Enforce after layout validation and before row import; reject entire file with zero rows stored and a plain-language message citing the breached limit(s) (FR-009).

**Rationale**: Fixed caps from spec Session 2026-12-30; bounds memory and import latency while staying above typical monthly exports (SC-005: under 500 rows).

**Alternatives considered**: Partial import up to cap (rejected by spec). 100k rows (rejected: weaker guardrail for v1 document store).

## Raw CSV and import metadata retention

**Decision**: Do not persist raw file bytes after parse. Do not persist import-session records, per-upload batch metadata, count roll-ups, grouped summaries, or per-row outcome messages after the run ends (FR-012). Ephemeral temp files during parse are allowed and must be deleted in `finally` blocks. Return full outcome DTOs to the web host for display only; hold in component or scoped memory until navigation away.

**Rationale**: Constitution privacy mandate and clarified FR-012 (supersedes earlier plan wording on "import session metadata").

**Alternatives considered**: Encrypted blob archive of originals (deferred). Persisting `SkippedReasonsJson` on uploads for export/history (rejected: FR-012).

## Import outcome surfacing (UI contract)

**Decision**: Session header shows **four** totals: rows processed (data rows across all files), net new transactions stored this run, duplicates skipped, and failed rows (FR-007). Per-file sections repeat the same four metrics scoped to that file; roll-ups must reconcile. Row-level messages (duplicates, failures, ambiguity) and file-level rejections appear **only** under the relevant file; session-wide `Messages` are for whole-run outcomes only. Within a file, collapse rows sharing the same stated reason into summary lines with counts; expansion shows each row with 1-based data row number, date, amount, and payee/name (FR-008). Groups split when stated detail differs (for example duplicate skips naming different earlier files). No live progress bar for v1; completion shows the outcome summary (spec edge case).

**Rationale**: FR-007, FR-008, Session 2026-12-30; existing `StatementImportSummary` is insufficient without session scope, four-metric header, grouping, and ephemeral lifecycle.

**Alternatives considered**: Flat per-row list only (rejected: spec requires grouped default). Persisted outcome for revisit (rejected: FR-012).

## Testing approach

**Decision**: Extend golden-file tests in `Potsure.Statements.Tests` for layout (named missing headers), GBP enforcement, in-file ID duplicates, and fallback keys. Add Infrastructure tests for multi-file run order, rollback on simulated failure, account-association rules, and **in-memory** outcome invariants (no reliance on reloaded upload/session entities for FR-007/FR-012). Add Playwright (C#) E2E for the `/import` first-time upload journey, grouped outcome interaction where feasible, and a 30-second ceiling check for typical fixtures (constitution II; see `tasks.md` T044–T045).

**Rationale**: Constitution mandates golden parsing tests and key journeys; persistence tests must align with FR-012.

**Alternatives considered**: Asserting `SkippedReasonsJson` after reload (superseded: outcome is ephemeral; assert on `StatementImportSessionResult` returned from import API).