# Contract: Statement import outcome

**Consumers**: `Potsure.Web` Import feature, Infrastructure tests  
**Producer**: `Potsure.Infrastructure.Features.Import` session orchestrator  
**Persistence**: **None** after the HTTP/import operation returns; UI holds the payload until the user leaves the import flow (FR-012).

## Run result (wizard completion)

```text
StatementImportSessionResult
├── RowsProcessed: int           // data rows across all files (header excluded)
├── NetNewStoredCount: int       // transactions newly persisted this run
├── DuplicateCount: int
├── FailedRowCount: int
├── AmbiguityWarningCount: int   // subset of net new with ambiguity (also counted in NetNewStoredCount)
├── Files: FileImportResult[]
└── Messages: string[]           // whole-run only; not a copy of per-file row/file text (FR-007)
```

**Roll-up invariants (FR-007)**:

- `RowsProcessed` = sum of per-file `RowsProcessed`.
- `DuplicateCount` = sum of per-file `DuplicateCount`.
- `FailedRowCount` = sum of per-file `FailedRowCount`.
- `NetNewStoredCount` = sum of per-file net new stored (accepted rows that resulted in a new persisted transaction this run, including ambiguity accepts).

## Per-file result

```text
FileImportResult
├── FileName: string             // user-selected name; primary key for attribution in UI
├── Status: Completed | Failed | RejectedLayout | RejectedLimits | RejectedAccount | RolledBack
├── RowsProcessed: int
├── NetNewStoredCount: int
├── DuplicateCount: int
├── FailedRowCount: int
├── AmbiguityWarningCount: int
├── FileMessages: string[]       // layout/limit/account/unexpected-stop explanations (not row groups)
└── RowOutcomeGroups: RowOutcomeGroup[]
```

## Row outcome group (default presentation)

```text
RowOutcomeGroup
├── Reason: string               // shared stated explanation
├── Count: int                   // number of rows in the group
├── Kind: Duplicate | Failed | AcceptedWithAmbiguity
└── Rows: ExpandedRowLine[]      // populated when UI expands the group
```

Rows that share a reason category but differ in stated detail (for example duplicate skips naming different earlier files) MUST be separate groups.

## Expanded row line

```text
ExpandedRowLine
├── RowNumber: int               // 1-based data row in source file (header not counted)
├── TransactionDate: date        // as read from CSV
├── Amount: decimal
├── PayeeOrName: string
└── Reason: string               // matches parent group Reason
```

## Row-level kinds (counting)

| Kind | `NetNewStoredCount` | `DuplicateCount` | `FailedRowCount` | `AmbiguityWarningCount` |
|------|---------------------|------------------|------------------|-------------------------|
| Accepted (new) | +1 | | | |
| AcceptedWithAmbiguity | +1 | | | +1 |
| Duplicate | | +1 | | |
| Failed | | | +1 | |

Whole-file rejection: all row counts zero for that file; explanation in `FileMessages` (and/or a single file-level line). No transactions stored for that file.

## Invariants (FR-007, FR-008, FR-012)

1. Every **data** row in a processed file is accounted for exactly once in counts and in exactly one `RowOutcomeGroup` or file-level outcome (layout/limit/account roll-back).
2. Collapsed group counts reconcile with `DuplicateCount` and `FailedRowCount` for that file.
3. Multi-file run: failure or roll-back of one file does not remove transactions already committed for earlier files in the same run (FR-013).
4. Cross-file duplicate `Reason` MUST name the earlier file in the run where the transaction was first accepted when applicable (FR-005).
5. Parse/validation failures MUST name the Monzo column or logical field in `Reason` (FR-008).
6. Layout rejection MUST name missing required headers in `FileMessages` (FR-002).
7. No raw CSV bytes in the contract payload.

## Account rejection

When `Status` is `RejectedAccount`, all counts are zero for that file, `FileMessages` includes the one Monzo account per user explanation, and no override is offered (FR-010).

## Compatibility note

`StatementImportSessionResult` may retain a correlation `Guid` for logging or in-run use; it MUST NOT be interpreted as a persisted import-session id (FR-012). Types such as `RowMessage` may remain for flat serialization in tests if they map to groups in the UI. Existing `StatementImportSummary` maps to a single-file subset of this contract.