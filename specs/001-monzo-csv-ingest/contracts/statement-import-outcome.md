# Contract: Statement import outcome

**Consumers**: `Potsure.Web` Import feature, Infrastructure tests, export snapshot  
**Producer**: `Potsure.Infrastructure.Features.Import` session orchestrator

## Session result (wizard completion)

```text
StatementImportSessionResult
├── SessionId: Guid
├── AcceptedCount: int          // includes AcceptedWithAmbiguity
├── DuplicateCount: int
├── FailedRowCount: int
├── AmbiguityWarningCount: int
├── Files: FileImportResult[]
└── Messages: string[]          // session-level plain-language lines
```

## Per-file result

```text
FileImportResult
├── UploadId: Guid
├── FileName: string
├── Status: Completed | Failed | RejectedLayout | RejectedLimits | RejectedAccount | RolledBack
├── AcceptedCount: int
├── DuplicateCount: int
├── FailedRowCount: int
├── AmbiguityWarningCount: int
└── RowMessages: RowMessage[]   // ordered for display; must cover every non-imported row
```

## Row message

```text
RowMessage
├── RowNumber: int              // 1-based CSV line where applicable; 0 for file-level
├── Kind: Accepted | Duplicate | Failed | AcceptedWithAmbiguity
└── Reason: string              // UK English, actionable
```

## Invariants (FR-007, FR-008)

1. Every data row in a processed file appears exactly once in the outcome: either increments `AcceptedCount`, `DuplicateCount`, `FailedRowCount`, or `AmbiguityWarningCount` with a `RowMessage`.
2. `AcceptedWithAmbiguity` increments both `AcceptedCount` and `AmbiguityWarningCount`; does not increment `FailedRowCount` or `DuplicateCount`.
3. Whole-file rejection yields zero new transactions for that file and a file-level `RowMessage` or `Messages` entry with reason.
4. Multi-file sessions: failure of one file does not remove transactions committed for earlier files in the same session.
5. No raw CSV content is returned or stored in the contract payload.

## Account rejection

When `Status` is `RejectedAccount`, `AcceptedCount` and all row counts are zero for that file, and `Messages` includes the one Monzo account per user explanation without offering override.

## Compatibility note

Existing `StatementImportSummary` maps to a single-file subset. Implementation may evolve types in Infrastructure but must preserve these semantic fields for the UI migration in tasks.