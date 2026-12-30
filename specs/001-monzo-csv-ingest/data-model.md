# Data model: Monzo CSV ingest

**Feature**: `001-monzo-csv-ingest` | **Date**: 2026-12-30

This slice extends the existing user-state document (`UserStateDocument` in `Potsure.Data`) consumed through `PotsureUserStateContext`. No new database technology. **Durable** state after an import run: `MonzoAccountAssociation` and accepted `Transaction` rows only (FR-012). Everything else about the batch is ephemeral (see below).

## MonzoAccountAssociation

Single Monzo account per user for v1 (FR-010).

| Field | Type | Rules |
|-------|------|--------|
| `Id` | `Guid` | Primary key |
| `OwnerKey` | `string` | Tenancy scope |
| `DisplayName` | `string?` | Optional user-facing label |
| `AccountFingerprint` | `string?` | Parsed from export when available; null when exports omit identity |
| `EstablishedAt` | `DateTimeOffset` | Set on first successful import |

**Relationships**: Optional 1:1 from `BudgetProfile.MonzoAccountId`.

**State transitions**:

- None → established on first successful import for owner.
- Established + conflicting fingerprint in later file → block file; no new transactions.

## Imported transaction (durable)

Normalised row from Monzo CSV (FR-003, FR-006).

| Field | Type | Rules |
|-------|------|--------|
| `MonzoTransactionId` | `string?` | Source ID when present |
| `TransactionDate` | `DateOnly` | Required |
| `TransactionTime` | `TimeOnly?` | Optional |
| `Amount` | `decimal` | Signed per Monzo export |
| `Currency` | `string` | Must be `GBP` at import |
| `Type` | `string` | Payment type from Monzo |
| `Name` | `string` | Payee or name |
| `Description` | `string?` | Empty when absent in source |
| `Kind` | `TransactionKind` | Classifier output (transfers, pot moves, etc.) |
| `DedupeKey` | `string` | Stable key for duplicate detection |

**Validation**: No invented optional fields (FR-004). Category/pot assignment deferred to later epics.

**Provenance**: The spec does not require retaining which CSV file produced a row after the run. If the codebase still carries `UploadBatchId` or similar for internal rollback during a run, it MUST NOT imply a persisted upload or session record survives FR-012 (prefer run-scoped tracking during import only).

## One-shot import run (ephemeral)

User action: select one or more CSV files and execute import once. Not stored in the document graph after completion.

| Concept | Lifetime | Purpose |
|---------|----------|---------|
| Run context | In-memory for `ImportSessionAsync` | Ordered file list, per-file staging, dedupe keys accepted earlier in the same run |
| File job | Per file in the run | Stream/parse, layout/limit checks, row outcomes |
| Import result | Returned to UI; discarded on navigation | Counts, per-file sections, grouped row summaries, expandable row detail |

**Rules**:

- No persisted import-session entity, batch file list, or outcome JSON (FR-012).
- Retry or inspect row-level detail: user starts a new import; only the ledger reflects prior accepts.

## Import outcome value objects (ephemeral only)

Mapped from [contracts/statement-import-outcome.md](./contracts/statement-import-outcome.md). Not entities; not written to `UserStateDocument`.

| Concept | Purpose |
|---------|---------|
| `RowOutcome` | Row number (1-based data row), date, amount, payee/name on expanded lines; kind (`Accepted`, `Duplicate`, `Failed`, `AcceptedWithAmbiguity`); reason text |
| `ReasonGroup` | Shared stated reason, count, expandable child row lines (FR-007, FR-008) |
| `FileOutcome` | File name, four metric counts, file-level messages, grouped row outcomes |
| `RunOutcome` | Session header four totals plus per-file outcomes; optional whole-run `Messages` only |

## De-duplication index (logical, in-run)

For each import run, load existing `DedupeKey` and `MonzoTransactionId` values for the owner from stored transactions. Maintain an in-memory set including keys accepted earlier in the same run and file order.

Fallback matching for ambiguity requires querying candidates with same date, amount, and normalised name among **stored** transactions (read-only during dedupe pass).

## Legacy / alignment note

Earlier design iterations modelled persisted `StatementImportSession` and `StatementUpload` entities with outcome JSON. Clarified FR-012 removes that persistence requirement. Implementation MAY still contain those types until refactored; new work SHOULD treat them as run-internal or remove them in favour of ephemeral orchestration (see [plan.md](./plan.md) gap table).