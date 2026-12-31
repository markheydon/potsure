---

description: "Task list for Monzo CSV ingest (E2-R1)"
---

# Tasks: Monzo CSV ingest

**Input**: Design documents from `/specs/001-monzo-csv-ingest/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: Included per constitution II and plan.md (golden parsing, Infrastructure session behaviour, quickstart filters). Not strict TDD ordering unless a task states otherwise.

**Organization**: Tasks grouped by user story for independent implementation and testing.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story label for story-phase tasks only

## Path Conventions

Per plan.md: `src/Potsure.Statements`, `src/Potsure.Infrastructure/Features/Import`, `src/Potsure.Data`, `src/Potsure.Web/Features/Import`, `tests/Potsure.Statements.Tests`, `tests/Potsure.Infrastructure.Tests`.

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Align shared constants and documentation references before entity and orchestration work.

- [X] T001 Confirm branch `001-monzo-csv-ingest` and feature artefacts under `specs/001-monzo-csv-ingest/` match `plan.md` structure
- [X] T002 [P] Add documented v1 import limits (10 MiB, 50 000 data rows per `research.md`) as named constants used by web and Statements preflight in `src/Potsure.Statements/` (new or existing limits type) and ensure `src/Potsure.Web/Security/UserInputSanitizer.cs` references the same size cap

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Session aggregate, persistence graph, and outcome contract types required before any user story.

**CRITICAL**: No user story implementation should merge without this phase complete.

- [X] T003 Add `StatementImportSessionEntity` with fields per `data-model.md` `StatementImportSession` (`Id`, `OwnerKey`, `StartedAt`, `CompletedAt`, `AcceptedCount`, `DuplicateCount`, `FailedRowCount`, `AmbiguityWarningCount`, `OutcomeSummaryJson`) in `src/Potsure.Data/Entities/PotsureEntities.cs`
- [X] T004 Extend `StatementUploadEntity` with `ImportSessionId` and `AmbiguityWarningCount`; confirm existing entity already maps `StatementUpload.Id`, `StatementUpload.OwnerKey`, `StatementUpload.FileName`, `StatementUpload.Status`, `StatementUpload.ImportedCount`, `StatementUpload.SkippedCount`, `StatementUpload.DedupedCount`, `StatementUpload.CreatedAt`, `StatementUpload.SkippedReasonsJson` per `data-model.md` in `src/Potsure.Data/Entities/PotsureEntities.cs`
- [X] T005 Extend `MonzoAccountAssociationEntity` with `EstablishedAt` and ensure `Id`, `OwnerKey`, `DisplayName` map per `data-model.md` `MonzoAccountAssociation.EstablishedAt`, `MonzoAccountAssociation.Id`, `MonzoAccountAssociation.OwnerKey`, `MonzoAccountAssociation.DisplayName` in `src/Potsure.Data/Entities/PotsureEntities.cs`
- [X] T006 Register import sessions on `UserStateDocument` and navigation from session to uploads in `src/Potsure.Data/Documents/UserStateDocument.cs`
- [X] T007 Migrate document schema for new session entity and extended fields in `src/Potsure.Infrastructure/Persistence/DocumentSchemaMigrator.cs`
- [X] T008 Wire session collection and upload `ImportSessionId` in `src/Potsure.Infrastructure/Persistence/PotsureUserStateContext.cs` and `src/Potsure.Infrastructure/Persistence/UserStateGraphHydrator.cs`
- [X] T009 [P] Add session outcome DTOs (`StatementImportSessionResult`, `FileImportResult`, `RowMessage`, status enum) matching `specs/001-monzo-csv-ingest/contracts/statement-import-outcome.md` in `src/Potsure.Infrastructure/Features/Import/` (new file such as `StatementImportOutcomeModels.cs`); document mapping from contract `FileImportResult.Status` values to persisted `data-model.md` `StatementUpload.Status` (`Rejected*` contract codes surface in DTO/messages; storage uses `Failed`/`Completed`/`RolledBack` per data model)
- [X] T010 [P] Add `StatementImportSessionRepository` or extend `StatementUploadRepository` for session CRUD in `src/Potsure.Infrastructure/Persistence/Repositories/`
- [X] T011 Introduce session-aware import entry point (e.g. `ImportSessionAsync` accepting ordered file streams) on `StatementImportService` in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs`, keeping single-file `ImportAsync` delegating or wrapping until UI migrates
- [X] T012 Register any new import services in `src/Potsure.Infrastructure/DependencyInjection.cs`

**Checkpoint**: Persistence and outcome types exist; orchestrator API callable from tests with one stub file.

---

## Phase 3: User Story 1 - Bring bank history into the app (Priority: P1) MVP

**Goal**: Multi-file Monzo CSV upload in one session, per-file validation independence, transactions persisted with single-account association, no minimum history length.

**Independent Test**: Per `spec.md` US1: upload valid fixture(s), confirm countable imported transactions and session summary; multi-file batch imports valid siblings when one file fails layout.

### Implementation for User Story 1

- [X] T013 [P] [US1] Update `MonzoAccountValidator` so identity-absent exports no longer return `ConfirmationRequired` after successful layout; establish association on first success per `research.md` in `src/Potsure.Statements/MonzoAccountValidator.cs` (`data-model.md` `MonzoAccountAssociation.AccountFingerprint`, `MonzoAccountAssociation.ConfirmedByUser`)
- [X] T014 [US1] Persist `MonzoAccountAssociation` on first successful file in session per `data-model.md` `MonzoAccountAssociation.Id`, `MonzoAccountAssociation.OwnerKey`, `MonzoAccountAssociation.DisplayName`, `MonzoAccountAssociation.EstablishedAt`, `MonzoAccountAssociation.AccountFingerprint` in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs`
- [X] T015 [US1] Implement ordered multi-file loop: create `StatementImportSession` with `StatementImportSession.Id`, `StatementImportSession.OwnerKey`, `StatementImportSession.StartedAt`; one `StatementUpload` per file with `ImportSessionId`; initialise and update `StatementUpload.ImportedCount` and `StatementUpload.SkippedCount` per file outcome; user batch order preserved per FR-005 in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs` (`data-model.md` fields above plus `StatementUpload.Id`, `StatementUpload.OwnerKey`, `StatementUpload.ImportSessionId`, `StatementUpload.FileName`, `StatementUpload.CreatedAt`)
- [X] T016 [US1] Enforce independent per-file layout rejection (no transactions stored for failed file; continue siblings) using `MonzoAccountValidator.IsMonzoLayout` and contracts in `specs/001-monzo-csv-ingest/contracts/monzo-csv-layout.md` within session orchestration in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs` (`data-model.md` `StatementUpload.Status`)
- [X] T017 [US1] Map accepted rows to `TransactionEntity` per `data-model.md` `Transaction.TransactionDate`, `Transaction.TransactionTime`, `Transaction.Amount`, `Transaction.Currency`, `Transaction.Type`, `Transaction.Name`, `Transaction.Description`, `Transaction.MonzoTransactionId`, `Transaction.Kind`, `Transaction.DedupeKey`, `Transaction.UploadBatchId` without inventing optional values when absent in source (FR-004) in import path inside `StatementImportService`
- [X] T018 [US1] Delete ephemeral temp paths in `finally` blocks after parse; never persist raw CSV bytes (FR-012) in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs`
- [X] T019 [US1] Replace single-file retention (`files[^1]`) with ordered multi-file selection and session import call in `src/Potsure.Web/Features/Import/Pages/ImportWizard.razor.cs` and `ImportWizard.razor`
- [X] T020 [US1] Display session-level `StatementImportSessionResult` (totals and per-file lines) in `src/Potsure.Web/Features/Import/Components/ImportSummaryView.razor`
- [X] T021 [US1] Add Infrastructure test multi-file session: valid + `not-monzo-layout.csv` rejects one file only in `tests/Potsure.Infrastructure.Tests/` (new `StatementImportSessionTests.cs` or extend existing import tests)

**Checkpoint**: First-time and multi-file happy path works in UI; SC-004 style manual check via quickstart section 3.

---

## Phase 4: User Story 2 - Add more statements without double counting (Priority: P2)

**Goal**: Cross-upload and cross-file de-duplication, batch-order wins, unchanged stored records on duplicate.

**Independent Test**: Per `spec.md` US2: two uploads with overlapping IDs; single stored transaction; duplicate count in outcome.

### Implementation for User Story 2

- [X] T022 [P] [US2] Align fallback de-duplication key to date + amount + normalised `Name` (not description-only) in `src/Potsure.Statements/TransactionDeduplicator.cs` and related types under `src/Potsure.Statements/Deduplication/` (`data-model.md` `Transaction.DedupeKey`, `Transaction.Name`)
- [X] T023 [US2] Within-file duplicate `Transaction ID`: keep first row in file order, skip later with stated duplicate reason per FR-005 in `src/Potsure.Statements/TransactionDeduplicator.cs` or orchestration row loop in `StatementImportService`
- [X] T024 [US2] Maintain in-memory dedupe index across files in session order plus existing owner keys (`MonzoTransactionId` and `DedupeKey`) per `data-model.md` de-duplication index in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs`
- [X] T025 [US2] On recognised duplicate: skip insert, increment `StatementUpload.DedupedCount` and `StatementImportSession.DuplicateCount`, do not mutate stored `TransactionEntity` per `data-model.md` `StatementUpload.DedupedCount`
- [X] T026 [US2] Implement fallback ambiguity: query multiple stored candidates with same date, amount, name; import row as new; emit `AcceptedWithAmbiguity` (increment `AmbiguityWarningCount`, not failed/duplicate) per contracts in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs` (`data-model.md` `StatementImportSession.AmbiguityWarningCount`, `StatementUpload.AmbiguityWarningCount`)
- [X] T027 [P] [US2] Extend golden/fixture tests for in-file ID duplicates and fallback file order in `tests/Potsure.Statements.Tests/TransactionDeduplicatorTests.cs` and fixtures under `tests/Potsure.Statements.Tests/Fixtures/`
- [X] T028 [US2] Extend `OverlappingImportsThroughStatementImportService_DedupeAndPreserveManualOverride` or add session-order dedupe test in `tests/Potsure.Infrastructure.Tests/ReimportAssignmentMemoryTests.cs` or `StatementImportSessionTests.cs`

**Checkpoint**: Re-upload and overlapping batch scenarios match SC-002; quickstart section 3 step 5 (second upload duplicates).

---

## Phase 5: User Story 3 - Understand failures and reject unsafe files (Priority: P3)

**Goal**: Clear rejection for wrong layouts, row-level failures, limits, account conflict, and per-file rollback on unexpected stop.

**Independent Test**: Per `spec.md` US3: non-Monzo CSV zero rows; invalid rows listed; over-limit whole-file reject; simulated mid-file failure rolls back that file only.

### Implementation for User Story 3

- [X] T029 [P] [US3] Enforce 50 000 data-row cap after layout validation and before row import with whole-file reject per `contracts/monzo-csv-layout.md` in `src/Potsure.Statements/MonzoImportValidator.cs` or `MonzoCsvParser.cs`
- [X] T030 [US3] Reject non-GBP rows individually; persist valid GBP rows; record reasons in skip JSON per FR-011 in parse/import path (`data-model.md` `Transaction.Currency`, `StatementUpload.SkippedReasonsJson`)
- [X] T031 [US3] Block file on conflicting account fingerprint with zero new transactions and user-visible one-account message per FR-010 in `src/Potsure.Statements/MonzoAccountValidator.cs` and orchestration (`data-model.md` `MonzoAccountAssociation.AccountFingerprint`)
- [X] T032 [US3] Handle header-only or empty files with file-level outcome message and no phantom transactions in `src/Potsure.Infrastructure/Features/Import/StatementImportService.cs`
- [X] T033 [US3] On unexpected failure mid-file: roll back transactions and upload for that file only (`StatementUploadStatus.Failed` or `RolledBack`); leave prior files in session committed per FR-013 in `StatementImportService` using `UserStateExecutionStrategy` (`data-model.md` `StatementUpload.Status`)
- [X] T034 [US3] Aggregate row-level outcomes so every data row is counted exactly once; set `StatementImportSession.CompletedAt` when all files are terminal; roll up `StatementImportSession.AcceptedCount`, `StatementImportSession.FailedRowCount`, and ambiguity totals; optionally persist `StatementImportSession.OutcomeSummaryJson`; keep `StatementUpload.ImportedCount` and `StatementUpload.SkippedCount` aligned per `contracts/statement-import-outcome.md` invariants in `StatementImportService`
- [X] T035 [US3] Surface per-row and file-level UK English messages in UI without raw CSV in `src/Potsure.Web/Features/Import/Components/ImportSummaryView.razor`
- [X] T036 [P] [US3] Add or extend golden tests for non-GBP row, layout rejection, and limits using fixtures in `tests/Potsure.Statements.Tests/MonzoCsvParserTests.cs` and `MonzoAccountValidatorTests.cs`
- [X] T037 [US3] Add Infrastructure test for simulated mid-file failure rollback with sibling file success in `tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`
- [X] T038 [US3] Add Infrastructure test for over-limit file rejection with sibling import in `tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`

**Checkpoint**: quickstart sections 4–5 and SC-001, SC-003 spot checks pass.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Documentation, export compatibility, and end-to-end validation.

- [X] T039 [P] Map `StatementImportSessionResult` fields into export snapshot if user-facing export lists imports in `src/Potsure.Infrastructure/Features/Export/ExportSnapshotBuilder.cs` (preserve semantic fields from contract)
- [X] T040 [P] Add XML documentation on new public import APIs per constitution V in `src/Potsure.Infrastructure/Features/Import/` and touched `Potsure.Statements` public types
- [X] T041 Remove or narrow obsolete account-confirmation UI paths that contradict FR-010 in `src/Potsure.Web/Features/Import/Pages/ImportWizard.razor` when T013/T019 complete
- [X] T044 Add or extend Playwright (C#) test project (central package management in `Directory.Packages.props` when implementing) with one end-to-end journey: navigate to `/import`, upload `tests/Potsure.Statements.Tests/Fixtures/monzo-golden-valid.csv`, assert session outcome shows expected accepted count (constitution II, FR-001)
- [X] T045 [P] Add Playwright or Infrastructure import timing assertion: typical fixture (`monzo-golden-valid.csv`, fewer than 500 data rows) completes import within 30 seconds wall-clock (SC-005); document relaxed threshold or `[Trait]` skip for slow CI agents if needed in test code
- [X] T042 Run `specs/001-monzo-csv-ingest/quickstart.md` commands (`dotnet test` Monzo and Import filters, Playwright when T044–T045 complete, manual AppHost spot checks)
- [X] T043 Run PR verification gates from `AGENTS.md` (`scripts/verify-no-em-dash.sh`, `dotnet format`, build, test) after T044–T045 when Playwright is on the solution filter

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup; **blocks all user stories**.
- **User Story 1 (Phase 3)**: Depends on Foundational; MVP.
- **User Story 2 (Phase 4)**: Depends on Foundational; integrates with US1 session loop (complete US1 orchestration before dedupe ambiguity in production UI).
- **User Story 3 (Phase 5)**: Depends on Foundational; can overlap US2 in Statements layer (T029–T031) once T011 exists.
- **Polish (Phase 6)**: Depends on user stories required for slice sign-off (US1–US3); T044–T045 before T042–T043.

### User Story Dependencies

| Story | Depends on | Notes |
|-------|------------|--------|
| US1 (P1) | Phase 2 | No other story required for MVP |
| US2 (P2) | Phase 2, US1 session loop (T015) | Dedupe needs multi-file order from US1 |
| US3 (P3) | Phase 2 | Rollback/limit tests need session API from T011; UI messaging best after T020 |

### Within Each User Story

- Statements/parser changes (marked [P]) can proceed in parallel with Data entities only before orchestration wires them.
- Orchestration tasks T014–T018 depend on T003–T012.
- Web tasks T019–T020 depend on T009 and T011.

### Parallel Opportunities

- Phase 1: T002 parallel with T001.
- Phase 2: T009, T010 parallel after T003–T006 sketched.
- Phase 4: T022 and T027 parallel.
- Phase 5: T029 and T036 parallel.
- Phase 6: T039, T040, and T045 parallel (T045 after T044 if Playwright-only).
- Different stories: After Phase 2, one developer can own Statements limits (US3 T029) while another builds US1 web (T019).

---

## Parallel Example: User Story 1

```bash
# After Phase 2 checkpoint:
# Developer A: T013 MonzoAccountValidator + T014 association persistence
# Developer B: T019 ImportWizard multi-file UI (stub orchestrator in tests until T015 lands)
# Developer C: T021 Infrastructure multi-file rejection test (against T015 when ready)
```

---

## Implementation Strategy

### MVP First (User Story 1 only)

1. Complete Phase 1–2.
2. Complete Phase 3 (US1).
3. **STOP and validate** via quickstart sections 1–3.
4. Demo first-time import without requiring three months of history.

### Incremental Delivery

1. Foundation → US1 (import works) → US2 (trustworthy dedupe) → US3 (failure transparency) → Polish.

### Suggested MVP scope

- **MVP (demo only)**: Phases 1–3 (tasks T001–T021) proves first-time multi-file ingest in the UI. **Slice sign-off requires Phases 1–6**: US2 (FR-005 ambiguity warnings), US3 (FR-009 limits, FR-013 rollback, FR-011 row currency), polish, and constitution II Playwright (T044–T045).

---

## Notes

- `TransferExcludedCount`: existing classifier path unchanged in E2-R1; no new task unless import mapping changes (`data-model.md` `StatementUpload.TransferExcludedCount`).
- Playwright E2E for `/import` is required in this slice via T044–T045 (constitution II); quickstart section 3 remains optional manual confirmation alongside automated journeys.
- Phase 6 task IDs are ordered by dependency (T044–T045 before T042–T043), not numeric sort.
- Every task ID uses strict checklist format for `/speckit-implement` consumption.

## Phase 7: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-29): behaviour tests and E2E assurances claimed by Phase 5–6 tasks, plus row-level outcome traceability.

- [X] T046 Add Infrastructure test simulating unexpected failure mid-file with a sibling file already committed; assert `FileImportStatus.RolledBack`, zero transactions for the failed file, and prior file rows remain stored per T037/FR-013 (`tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`) (missing)
- [X] T047 Add Infrastructure test seeding multiple stored transactions without Monzo IDs that match date, amount, and normalised name; import a new row without an ID and assert `AcceptedWithAmbiguity`, `AmbiguityWarningCount`, and no failed-row increment per FR-005/T026 (`tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`) (missing)
- [X] T048 Harden `ImportPlaywrightTests` so CI cannot pass without running the journey: install Playwright browsers in CI or fail/skip explicitly (not silent return) when Chromium is unavailable; keep `POTSURE_SKIP_PLAYWRIGHT` for local opt-out per constitution II/T044 (`tests/Potsure.Web.Tests/ImportPlaywrightTests.cs`, `.github/workflows/ci.yml`) (partial)
- [X] T049 Propagate 1-based CSV source row numbers through parse models and emit them on duplicate and ambiguity `RowMessage` entries so every non-imported data row is identifiable per FR-008 and `contracts/statement-import-outcome.md` (`src/Potsure.Statements/MonzoCsvParser.cs`, `StatementImportService` row message loop) (partial)

## Phase 8: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-29, second pass).

- [X] T050 Enforce v1 per-file data-row cap on total CSV data lines (header excluded), not only successfully parsed GBP rows; whole-file `RejectedLimits` with zero transactions stored when count exceeds `MonzoImportLimits.MaxDataRowsPerFile` per FR-009, `research.md`, and `contracts/monzo-csv-layout.md` (`src/Potsure.Statements/MonzoCsvParser.cs`, `MonzoImportValidator.cs`, `StatementImportService` pre-import check) (partial)

## Phase 9: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-30): layout rejection messaging, session duplicate attribution, and import outcome UI grouping per spec clarifications.

- [X] T051 Name missing required Monzo headers in whole-file layout rejection messages using `MonzoColumnMappingPreview.MissingRequiredHeaders` in `StatementImportService`, `ImportWizard` preview errors, and `ImportSummaryView` layout descriptions per FR-002, US3/AC1, and `contracts/monzo-csv-layout.md` (partial)
- [X] T052 Track the first-accepting file name per dedupe key during `ImportSessionAsync` and include that file name in cross-file duplicate `RowMessage` reasons (not generic "earlier file or upload") per FR-005 and US1/AC2 (partial)
- [X] T053 Restructure `ImportSummaryView` so session roll-up totals stay at the top and each file has its own section listing that file's file-level and row-level messages (with file name), not a single undifferentiated list per FR-007 and Session 2026-12-30 clarifications (partial)
- [X] T054 Keep per-file account rejection explanations only on the rejected file's `RowMessages`; do not add the same text to `StatementImportSessionResult.Messages` per FR-007 (contradicts)
- [X] T055 Name the Monzo column or logical field in row parse/validation failure text (for example `Currency`, `Date`, `Amount`) in `MonzoCsvParser` and related validation paths per FR-008 and FR-011 (partial)
- [X] T056 Extend `StatementImportSessionTests` (or golden layout tests) to assert `RejectedLayout` outcomes name missing required headers for `not-monzo-layout.csv` per FR-002 (missing)

## Phase 10: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-30, post Phase 9).

- [X] T057 Replace the generic `MonzoCsvParser` catch-all parse message with field-specific reasons (for example invalid `Amount`, `Type`, or `Name`) so each failed row names the column or logical field per FR-008 and US3/AC2 (partial)
- [X] T058 Add actionable UK English guidance when a file completes with zero accepted rows (header-only, empty data, or all rows failed), for example prompting the user to fix the export or download again from Monzo, per US3/AC3 and spec edge cases (partial)
- [X] T059 Persist per-file outcome messages needed for FR-012: include cross-file duplicate and ambiguity `RowMessage` text in `StatementUpload.SkippedReasonsJson` (or equivalent), persist file-level rejection reasons when `FailAsync` runs for layout/limit/account failures, and serialize session-level messages (including post-import attribution warnings) into `StatementImportSession.OutcomeSummaryJson` after all session processing finishes (partial)

## Phase 11: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-30, post Phase 10).

- [X] T060 Persist in-file duplicate skip reasons in `StatementUpload.SkippedReasonsJson` with the same `Row {n}:` prefix used for other row outcomes (use `FormatSkippedReason` for `WithinFileDuplicateSkip` entries) per FR-012 (`StatementImportService.ProcessFileInSessionAsync`, line ~387) (partial)
- [X] T061 Add golden `MonzoCsvParser` tests asserting field-named failure reasons for invalid `Amount` and invalid `Date` rows per FR-008 and T057 (`tests/Potsure.Statements.Tests/MonzoCsvParserTests.cs`) (missing)
- [X] T062 Extend `StatementImportSessionTests` to reload `StatementUpload` entities after import and assert `SkippedReasonsJson` contains cross-file duplicate text, ambiguity warning text, and `MonzoImportUserMessages.NoTransactionRowsInFile` when applicable per FR-012 and T059 (`tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`) (partial)
- [X] T063 Assert rolled-back upload `SkippedReasonsJson` includes the file failure reason in `SimulatedMidFileFailure_RollsBackFailedFile_KeepsPriorFileInSession` per FR-013 and T046 (`tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`) (partial)

## Phase 12: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-30): FR-012 durable state vs persisted session/upload audit trail, and import outcome contract grouping/metrics in DTOs and UI.

- [X] T064 Refactor `ImportSessionAsync` and persistence so durable user state after import holds only `Transaction` rows and `MonzoAccountAssociation` per FR-012 and `data-model.md` (stop persisting `StatementImportSession`/`StatementUpload` outcome roll-ups, `OutcomeSummaryJson`, and `SkippedReasonsJson`; use run-scoped in-memory tracking for ordered files and per-file rollback instead of upload entities) (`StatementImportService`, `Potsure.Data` entities/graph, repositories, migrator) (contradicts)
- [X] T065 Extend `StatementImportSessionResult` and `FileImportResult` with `RowsProcessed`, `NetNewStoredCount`, separate `FileMessages`, and `RowOutcomeGroup`/`ExpandedRowLine` shapes per `contracts/statement-import-outcome.md`; populate counts (including `TotalDataLineCount` per file) and roll-up invariants in `StatementImportService` per FR-007 (partial)
- [X] T066 Update `ImportSummaryView` session header and each file section to show the four FR-007 metrics (rows processed, net new stored, duplicates skipped, failed rows) and render `RowOutcomeGroup` summaries with `BbCollapsible` expansion to row lines that include data row number, date, amount, and payee or name per FR-007, FR-008, and US1/AC2 (partial)
- [X] T067 Thread date, amount, and payee or name from `MonzoCsvRow` (and parse errors where available) into duplicate, failed, and ambiguity row outcomes so expanded lines match the contract without re-reading CSV per FR-008 (`StatementImportOutcomeModels`, row message construction in `StatementImportService`, parser error payloads as needed) (partial)
- [X] T068 Replace Infrastructure tests that reload `StatementUpload.SkippedReasonsJson` or session outcome JSON with assertions on the ephemeral `StatementImportSessionResult`/`FileImportResult` returned from `ImportSessionAsync` after T064–T065 per FR-012 and constitution II (`tests/Potsure.Infrastructure.Tests/StatementImportSessionTests.cs`) (partial)

## Phase 13: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-30, post Phase 12).

- [X] T069 Populate failed-row `ExpandedRowLine` date, amount, and payee or name from the source CSV when a row fails parse or field validation (extend `MonzoParseError` / `RowFromParseError` and import row-message construction; golden or Infrastructure assertion for a non-GBP or invalid-date row) per FR-008, US3/AC2, and T067 (partial)

## Phase 14: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-31, post Phase 13).

- [X] T070 On column-mapping confirmation, aggregate **total data rows** (header excluded) and preview validation messages across every file in `_pendingFiles`, not only `_pendingFiles[^1]`; show batch totals before import per FR-007 and US1/AC2 (`ImportWizard.razor`, `ImportWizard.razor.cs`, optional `PreviewAsync` batch helper) (partial)
- [X] T071 Use `MonzoParseResult.TotalDataLineCount` (not successfully parsed row count alone) for pre-import row totals in `StatementImportPreview` and `ImportWizard` copy so pre-import metrics match post-import **rows processed** per FR-007 and spec edge-case clarifications (`StatementImportService.PreviewAsync`, `ImportWizard.razor`) (contradicts)
- [X] T072 When rejecting a file for `RejectedLimits` after parse, set per-file `RowsProcessed` to `TotalDataLineCount` while net new, duplicate, and failed import tallies remain zero; extend Infrastructure limit tests per FR-007 and spec edge cases (`StatementImportService.ProcessFileInSessionAsync`, `RejectedFile` helper) (partial)
- [X] T073 Complete FR-012 alignment: remove durable `StatementImportSession`/`StatementUpload` entities and repositories from the user-state graph (or migrate documents to drop legacy collections), keeping only transactions and `MonzoAccountAssociation`; update hydrator, schema migrator, and tests that seed upload entities per `data-model.md` and plan gap table (partial)

## Phase 15: Convergence

**Purpose**: Close gaps found by `/speckit-converge` (2026-12-31, post Phase 14).

- [X] T074 Stop using the last file's layout as the gate for the whole batch on mapping confirmation; scan every selected file (or adopt the first layout-supported file for the mapping table) so a valid Monzo CSV still reaches import when a sibling fails layout per US1/AC2 and FR-002 (`StatementImportService.PreviewBatchAsync`, `ImportWizard.razor.cs`) (contradicts)
- [X] T075 Set per-file `RowsProcessed` to `MonzoParseResult.TotalDataLineCount` on `RejectedAccount` after parse (not zero) while net new, duplicate, and failed-row tallies stay zero per FR-007 and spec edge cases (`StatementImportService.ProcessFileInSessionAsync`, `RejectedFile`) (partial)
- [X] T076 Set per-file `RowsProcessed` on `RolledBack` to the counted `TotalDataLineCount` when parse completed before the unexpected stop; extend `SimulatedMidFileFailure_RollsBackFailedFile_KeepsPriorFileInSession` per FR-007 (`StatementImportService` catch path, `StatementImportSessionTests`) (partial)
- [X] T077 Add Infrastructure test asserting `PreviewBatchAsync` sums `TotalDataLineCount` and preview parse errors across two fixtures and that pre-import totals match post-import session roll-up for the same files per T070/FR-007 (`StatementImportSessionTests` or dedicated preview test) (missing)