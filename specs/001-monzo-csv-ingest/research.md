# Research: Monzo CSV ingest

**Feature**: `001-monzo-csv-ingest` | **Date**: 2026-12-29

## Monzo CSV column layout (v1)

**Decision**: Accept exports whose header row includes at least `Date`, `Type`, `Name`, `Amount`, and `Currency` (ordinal case-sensitive match on header names). Map optional columns `Time`, `Transaction ID`, `Description`, `Money Out`, and `Money In` when present. Reject files missing any required header before row import.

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

## Multi-file import session

**Decision**: Introduce an import **session** aggregate that owns ordered file jobs. Process files in the order the user selected in the UI. Each file gets its own `StatementUpload` record and per-file outcome. Layout failure or whole-file rejection on one file does not block others (FR-002, FR-009, FR-013).

**Rationale**: Spec requires independent per-file validation and batch-order de-duplication (FR-005). Current `ImportWizard` only retains the last selected file.

**Alternatives considered**: Single merged upload entity (rejected: loses per-file rollback and reporting).

## Per-file transactional boundaries

**Decision**: Commit each successfully completed file in one unit of work. On unexpected failure mid-file, roll back all transactions and upload metadata for that file only (`StatementUploadStatus.Failed` or `RolledBack`), and leave prior files in the same session committed (FR-013). Row-level validation failures are normal completion, not rollback triggers.

**Rationale**: Aligns with `UserStateExecutionStrategy` usage in `StatementImportService` and spec edge cases.

**Alternatives considered**: Session-wide single transaction (rejected: one bad file would undo valid siblings).

## De-duplication rules

**Decision**:

1. Primary key: Monzo `Transaction ID` when non-empty (trimmed, ordinal).
2. Within one file, duplicate IDs: keep first row in file order; skip later rows with stated duplicate reason (FR-005).
3. Across files in a session, process in user order; earlier stored or in-batch row wins.
4. Fallback when ID absent: match stored rows on `TransactionDate`, `Amount`, and normalised payee (`Name` field per spec; use `Description` only when spec allows payee **or** name - implement match on `Name` with optional normalisation consistent with existing `DescriptionNormalizer` rules applied to `Name`).
5. Exactly one stored candidate: skip as duplicate. Zero candidates: import. Multiple candidates: import as new, emit **ambiguity warning** (not failed row, not duplicate count).

**Rationale**: FR-005 and clarifications; ambiguity must not auto-merge.

**Alternatives considered**: Auto-pick newest or first candidate on ambiguity (rejected). Using only description for fallback (rejected: spec names payee/name).

## v1 file size and row limits

**Decision**:

- Maximum file size: **10 MiB** (aligned with `UserInputSanitizer.MaxUploadBytes`).
- Maximum data rows per file: **50 000** (excluding header). Enforce after layout validation and before row import; reject entire file with zero rows stored and a plain-language message citing both limits (FR-009).

**Rationale**: 10 MiB already enforced at the web boundary; row cap bounds memory and import latency for multi-year uploads while staying above typical monthly exports (SC-005: under 500 rows).

**Alternatives considered**: Partial import up to cap (rejected by spec). 100k rows (rejected: weaker guardrail for v1 document store).

## Raw CSV retention

**Decision**: Do not persist raw file bytes after parse. Persist normalised `Transaction` rows, `StatementUpload` / session metadata, and serialised skip or error reasons only (FR-012). Ephemeral temp files during parse are allowed and must be deleted in `finally` blocks.

**Rationale**: Constitution privacy mandate and FR-012.

**Alternatives considered**: Encrypted blob archive of originals (deferred: out of scope).

## Import outcome surfacing

**Decision**: Session summary exposes totals: accepted (including ambiguity warnings), skipped duplicates, failed rows, and per-file status lines. Duplicate and failure reasons must be user-visible strings (constitution: no silent drops). Transfer/pot-movement classification may continue to store rows but is **out of scope** for this slice's acceptance criteria unless product later narrows FR-003; report `TransferExcludedCount` only if existing behaviour is kept for budgeting, documented as non-FR in tasks.

**Rationale**: FR-007, FR-008; existing `StatementImportSummary` is a starting point but lacks session scope and ambiguity warnings.

**Alternatives considered**: Dropping internal transfer rows entirely (would change downstream budgeting; not specified in E2-R1 spec).

## Testing approach

**Decision**: Extend golden-file tests in `Potsure.Statements.Tests` for layout, GBP enforcement, in-file ID duplicates, and fallback keys. Add Infrastructure tests for multi-file session order, rollback on simulated failure, and account-association rules. Add Playwright (C#) E2E for the `/import` first-time upload journey and a 30-second ceiling check for typical fixtures (constitution II; see `tasks.md` T044–T045).

**Rationale**: Constitution mandates golden parsing tests and key journeys.

**Alternatives considered**: Snapshot-only tests (rejected by constitution).