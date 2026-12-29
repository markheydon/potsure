# Data model: Monzo CSV ingest

**Feature**: `001-monzo-csv-ingest` | **Date**: 2026-12-29

This slice extends the existing user-state document (`UserStateDocument` in `Potsure.Data`) consumed through `PotsureUserStateContext`. No new database technology; entities are persisted in the owner's encrypted document graph (E1 platform).

## MonzoAccountAssociation

Single Monzo account per user for v1 (FR-010).

| Field | Type | Rules |
|-------|------|--------|
| `Id` | `Guid` | Primary key |
| `OwnerKey` | `string` | Tenancy scope |
| `DisplayName` | `string?` | Optional user-facing label |
| `AccountFingerprint` | `string?` | Parsed from export when available; null when exports omit identity |
| `EstablishedAt` | `DateTimeOffset` | Set on first successful import (new) |
| `ConfirmedByUser` | `bool` | Legacy flag; v1 ingest treats first successful import as establishment when fingerprint absent. Prefer `AssociationEstablished` semantics in code over blocking confirmation (see research.md) |

**Relationships**: Optional 1:1 from `BudgetProfile.MonzoAccountId`.

**State transitions**:

- None → established on first successful import for owner.
- Established + conflicting fingerprint in later file → block file; no new transactions.

## StatementImportSession (new aggregate)

User-initiated batch of one or more CSV files in a single wizard run (spec: Statement upload at session level).

| Field | Type | Rules |
|-------|------|--------|
| `Id` | `Guid` | Primary key |
| `OwnerKey` | `string` | Tenancy scope |
| `StartedAt` | `DateTimeOffset` | Session start |
| `CompletedAt` | `DateTimeOffset?` | When all files terminal |
| `AcceptedCount` | `int` | Sum of accepted rows across files |
| `DuplicateCount` | `int` | Sum of skipped duplicates |
| `FailedRowCount` | `int` | Sum of row-level failures |
| `AmbiguityWarningCount` | `int` | Rows accepted with ambiguity warnings |
| `OutcomeSummaryJson` | `string` | Serialised session-level messages (optional) |

**Relationships**: 1:N to `StatementUpload` via new `ImportSessionId` foreign key.

## StatementUpload (existing, extended)

Per-file import attempt within a session.

| Field | Type | Rules |
|-------|------|--------|
| `Id` | `Guid` | Primary key |
| `ImportSessionId` | `Guid` | Required for wizard-driven imports (new) |
| `OwnerKey` | `string` | Tenancy scope |
| `FileName` | `string` | Original name; not raw content |
| `Status` | `StatementUploadStatus` | `Pending`, `Completed`, `Failed`, `RolledBack` |
| `ImportedCount` | `int` | Accepted transactions from this file |
| `SkippedCount` | `int` | Row-level parse/validation failures |
| `DedupedCount` | `int` | Skipped duplicates |
| `AmbiguityWarningCount` | `int` | New: accepted with ambiguity |
| `TransferExcludedCount` | `int` | Existing optional metric |
| `SkippedReasonsJson` | `string` | JSON array of user-visible strings |
| `CreatedAt` | `DateTimeOffset` | Upload start |

**Validation**:

- Whole-file rejection: layout invalid, account conflict, over size/row limit, or unexpected failure (zero imported rows, `Failed` or `RolledBack`).
- Partial success: valid rows stored, failures listed in `SkippedReasonsJson`.

**Relationships**: 1:N `Transaction` via `UploadBatchId`.

## Transaction (imported ledger line)

Normalised row from Monzo CSV (FR-003).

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
| `UploadBatchId` | `Guid` | Provenance |

**Validation**: No invented optional fields (FR-004). Category/pot assignment deferred to later epics.

## Import outcome messages (value objects, not persisted separately)

| Concept | Purpose |
|---------|---------|
| `RowOutcome` | Row number, kind (`Accepted`, `Duplicate`, `Failed`, `AcceptedWithAmbiguity`), reason text |
| `FileOutcome` | File name, status, counts, row outcomes summary |
| `SessionOutcome` | Aggregated counts and per-file outcomes for UI |

Persisted form: counts on session/upload entities plus `SkippedReasonsJson` (and optional `OutcomeSummaryJson` on session).

## De-duplication index (logical)

For each import, load existing `DedupeKey` and `MonzoTransactionId` presence for the owner. During batch processing, maintain an in-memory set including keys accepted earlier in the same session and file order.

Fallback matching for ambiguity requires querying candidates with same date, amount, and normalised name among stored transactions (read-only during dedupe pass).