# Feature Specification: Monzo CSV ingest

**Feature Branch**: `001-monzo-csv-ingest`

**Created**: 2025-12-29

**Status**: Draft

**Input**: User description: "Parent roadmap specs/statement-import/roadmap.md E2-R1. Ref docs/product-specification.md section 9.1 (FR-1 to FR-5)."

**Programme context**: Epic E2 (Statement import). Parent slice ID E2-R1. Depends on epic E1 (platform and trust) for a safe place to store uploads and user data. **Out of this slice**: recurring-pattern detection, budget categorisation, and financial reports (covered by later epics). **Also out of this slice**: persisted import-session records, import history, and resuming or reopening a previous import run (each import is a one-shot action; only accepted transactions persist).

## Clarifications

Clarification sessions use the calendar date when each batch of answers was recorded. **Created** (2025-12-29) is the feature start; **Session 2026-12-29** captures plan-phase refinements.

### Session 2026-12-30

- Q: After import completes, should the system persist any record of the import batch, file list, or outcome detail beyond the transactions that were stored? → A: No; one-shot import only—show outcome for that run, then discard batch and outcome detail; retry by starting a new import.
- Q: After the user leaves the import outcome screen, must they still be able to open that import session later and see grouped summaries with expandable row-level detail? → A: No; there is no persisted import session to reopen—outcome detail exists only for the current import run before the user moves on.
- Q: When a user expands a grouped summary to row-level lines, what must each expanded line include so they can find that row in their CSV? → A: Data row number plus date, amount, and payee or name on every line.
- Q: When many rows in one file share the same stated outcome reason, how should those rows appear in that file's section by default? → A: Grouped by reason within each file with counts; user can expand a group for full row-by-row lines.
- Q: When several CSV files are imported in one session, what should the session-level totals at the top of the import outcome represent? → A: Four metrics: total data rows processed across all files, net new transactions stored this session, duplicates skipped, and failed rows.
- Q: When a session includes multiple CSV files, how should the import outcome present row-level and file-level messages so the user knows which file each message refers to? → A: Group messages under each file; session totals at top; per-file sections list that file's row-level and file-level messages.
- Q: When one file in a multi-file batch is rejected because required Monzo column headers are missing or do not match the accepted layout, should the per-file message list the missing or unexpected header names, or only a generic unsupported-layout explanation? → A: Per-file message names which required Monzo headers are missing (may note the file is not a supported Monzo export).
- Q: When a data row in one file of a multi-file session fails because a mapped Monzo field cannot be parsed, should the per-file row message name the column or logical field that failed? → A: Name the column or logical field and the problem in plain language.
- Q: When a row is skipped as a duplicate because the same transaction was already accepted from an earlier file in the same multi-file session, should the duplicate row message name that earlier file? → A: Duplicate row message names the earlier file in the session where the transaction was first accepted.
- Q: In a multi-file import session, should explanations that clearly belong to one file appear only under that file's outcome section, or may the same text also be shown in a separate session-wide message list? → A: File and row explanations only under the relevant file; session-wide lines only for whole-session outcomes.
- Q: For v1, what fixed per-file maximums should FR-009 state in this spec (reject whole file when either cap is exceeded)? → A: 10 MiB file size and 50,000 data rows per file (header excluded).

### Session 2026-12-29

- Q: When de-duplication fallback finds more than one stored transaction with the same date, amount, and payee or name, should the importer reject that CSV row or store it as a new transaction? → A: Store as a new transaction; surface an ambiguity warning in the import outcome (not a failed row).
- Q: When a Monzo CSV export contains no account identity field, how should the system treat the upload? → A: Accept on successful parse; first import establishes association; later uploads auto-accept unless a conflicting identity appears in the file.
- Q: When the same transaction appears in multiple files uploaded in one session, which import order defines the “first” stored record for de-duplication? → A: Process files in the user’s chosen batch order; earlier file wins.
- Q: If one Monzo CSV file contains two or more rows with the same source transaction ID, what should happen? → A: Keep the first row in file order; skip later rows as duplicates with a stated reason.
- Q: In one upload session with multiple CSV files, if one file fails Monzo layout validation, what should happen to the other files in the batch? → A: Import each valid file independently; reject invalid files per-file only.
- Q: If processing a file stops unexpectedly before that file finishes, after some rows from that file were already accepted in this import run, should those accepted rows be kept or rolled back? → A: Roll back all new rows from that file in this run; report the file as failed; leave rows from other files in the same batch that already completed successfully.
- Q: When a single Monzo CSV file exceeds documented size or row limits for v1, should the system reject that entire file with no transactions stored, or import rows up to the limit? → A: Reject the entire over-limit file with zero transactions stored; plain-language limit message; other within-limit files in the same batch still import.

### Session 2025-12-29

- Q: When a Monzo CSV row has a currency other than GBP, should the system reject only that row (and import valid GBP rows from the same file) or reject the entire file with no transactions stored? → A: Reject each non-GBP row only; import valid GBP rows; list failed rows in the outcome summary.
- Q: When the same transaction appears in a newly uploaded file and is already stored from an earlier import, should the system keep the existing stored record unchanged and count the new row as a skipped duplicate, or replace the stored record with the data from the newest upload? → A: Keep the existing stored transaction; skip the duplicate row; report it in the duplicate count.
- Q: When the Monzo source transaction identifier is missing on a row, how should the system decide that two rows from different uploads are the same transaction for de-duplication? → A: Fallback match on date + amount + payee or name; if multiple candidates exist, report ambiguity and do not auto-de-duplicate.
- Q: After a Monzo CSV file is parsed successfully, should the system retain the original uploaded file content for the user, or keep only the normalised imported transactions and import session metadata? → A: Do not persist raw CSV after successful parse; keep normalised transactions and import session metadata only. *(Superseded 2026-12-30: persist accepted transactions only; no import-session metadata—see FR-012 and Session 2026-12-30.)*
- Q: When an upload's Monzo export includes account identity that clearly conflicts with the user's already-established Monzo account association, should the system block the upload with no new transactions stored, or ask the user to confirm it is still the same account before importing? → A: Block the upload; store no transactions from that file; explain one Monzo account per user.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Bring bank history into the app (Priority: P1)

A Monzo customer exports one or more statement CSV files from their bank and uploads them in a single session so the app can use real transaction history instead of manual typing. They may start with only one month of history; the app must not block them for having less than three months.

**Why this priority**: Without trustworthy import, every later budgeting feature lacks ground truth. This is the minimum viable entry point for the product.

**Independent Test**: Upload valid Monzo CSV file(s) from one account and confirm the user sees a complete, countable list of imported transactions with no silent omissions.

**Acceptance Scenarios**:

1. **Given** the user has a valid Monzo-format CSV for their account, **When** they upload it, **Then** every data row becomes an imported transaction the user can review and **Then** the upload summary states how many transactions were accepted.
2. **Given** the user selects multiple Monzo CSV files from the same account in one session, **When** import completes, **Then** transactions from all accepted files are available together with a single account association for that user, **Then** any file that fails layout validation is rejected on its own with no transactions stored from that file while other valid files in the batch still import, and **Then** the outcome shows session-level totals (rows processed, net new stored, duplicates skipped, failed rows) plus per-file sections with matching counts that list each file's messages (failures, duplicates, ambiguity warnings, and layout or limit rejections) under that file's name.
3. **Given** the user uploads only one month of history on first use, **When** import completes, **Then** import succeeds and the user is not required to provide additional months to continue.

---

### User Story 2 - Add more statements without double counting (Priority: P2)

The user returns weeks later with newer exports or overlapping months (for example re-downloaded statements that share date ranges with files already uploaded). They expect each real-world payment or receipt to appear once only.

**Why this priority**: Lazy budgeters upload in bursts; overlapping exports are normal. Duplicate transactions would destroy trust in totals and any later plan-vs-actual views.

**Independent Test**: Upload two files that contain the same transaction identifier or equivalent duplicate signal, then verify the shared transaction appears once in the combined history.

**Acceptance Scenarios**:

1. **Given** a transaction already imported from an earlier file, **When** the user uploads a second file containing that same transaction, **Then** the transaction is not duplicated in the stored history and **Then** the user sees skipped duplicates reflected in counts and grouped summaries (expandable to row detail) while the originally stored record is unchanged.
2. **Given** the user uploads additional files for the same Monzo account, **When** import completes, **Then** the account association for that user remains consistent with prior uploads (one Monzo account per user in v1).

---

### User Story 3 - Understand failures and reject unsafe files (Priority: P3)

The user accidentally selects a non-Monzo CSV, a corrupted file, or a Monzo export that does not match the expected layout. They need an explicit explanation of what went wrong and which rows failed, not a partial import that hides problems.

**Why this priority**: Financial apps fail badly when users believe missing rows were imported. Clear rejection protects trust and aligns with product risk mitigation for unsupported layouts.

**Independent Test**: Attempt import with a non-Monzo CSV and with a Monzo-shaped file containing invalid rows; verify unsupported files are rejected outright and row-level errors are reported without dropping unexplained rows.

**Acceptance Scenarios**:

1. **Given** the user uploads a CSV that is not in the accepted Monzo layout or from another bank, **When** validation runs, **Then** import is rejected with a plain-language reason that names any missing required Monzo column headers for that file and **Then** no transactions from that file are stored.
2. **Given** a Monzo-format file where specific rows fail validation, **When** import completes, **Then** every failed row is reported under that file with a reason that names the Monzo column or logical field when parsing or validation of that field fails and **Then** the user sees grouped summaries by reason by default and **Then** can expand a group to see each failed row and why.
3. **Given** a file where no transaction rows can be imported successfully, **When** processing finishes, **Then** the user is told that nothing was imported and **Then** they receive actionable guidance (for example fix the file or export again from Monzo) and **Then** they can retry by starting a new import (no resume of the previous run).
4. **Given** import of a Monzo-format file stops unexpectedly before that file finishes, **When** the user views the outcome, **Then** no transactions from that file remain stored from this import run and **Then** the user sees that file reported as failed with a plain-language reason, while **Then** any other files in the same session that had already completed successfully remain imported.
5. **Given** a Monzo CSV file exceeds documented v1 size or row limits, **When** validation runs, **Then** no transactions from that file are stored and **Then** the user sees a plain-language limit message, while **Then** other within-limit files in the same session may still import.

---

### Edge Cases

- Empty CSV or header-only file: user sees a clear message; no phantom transactions.
- Very large multi-year upload in one session: v1 delivers **completion** feedback (session outcome summary when processing finishes) rather than a live in-session progress indicator; outcome shows session-level totals for rows processed, net new stored, duplicates skipped, and failed rows, with matching per-file counts grouped under each file without duplicating those explanations session-wide.
- Later upload appears to be from a different Monzo account than earlier uploads: block the entire file before storing new transactions; explain the one-account-per-user rule; do not offer override or confirmation to import despite conflicting account identity.
- Export with no account identity field: treat a successful parse as belonging to the user's linked Monzo account; first successful import establishes the association; subsequent uploads without identity data proceed without an extra confirmation step unless the file later exposes an identity that conflicts with the established association.
- Mixed batch in one session (some valid Monzo files, some unsupported layouts): each file is validated and processed independently; unsupported files are rejected with no transactions stored from those files and the per-file message names missing required Monzo headers when applicable; valid files in the same session still import and contribute to the session outcome summary; row-level and file-level messages appear under the relevant file in the outcome, not only as an undifferentiated session-wide list.
- Duplicate detection when source transaction identifiers are missing on some rows: match on posting date, amount, and payee or name; if exactly one stored transaction matches, treat as duplicate and skip per FR-005; if zero candidates match, import as a new transaction; if multiple candidates match, import as a new transaction and report an ambiguity warning in the import outcome (do not count as a failed row).
- Currency other than GBP in a row: reject that row only (do not reject the whole file); import other valid GBP rows; report each failed row under that file with a clear reason that names the currency field when applicable; v1 assumes GBP for budgeting and must not convert or misstate foreign-currency amounts.
- Overlapping statement periods across files: de-duplication still applies; user sees net new transactions added versus duplicates skipped.
- Multiple files in one session sharing transactions: process files in the order the user selected for the batch; the first occurrence across that order is stored and later occurrences are skipped duplicates per FR-005; under the later file they appear in grouped duplicate summaries (expandable) that name the earlier file where the transaction was first accepted in that session when applicable.
- Many rows in one file with the same skip or failure reason: default outcome shows one summary line per distinct stated reason with count; user expands to row-level lines without changing stored import results.
- Repeated source transaction identifier within one file: import the first row in file order; skip subsequent rows with the same identifier as duplicates in the import outcome with a stated reason.
- Unexpected stop before a file finishes (for example system error mid-import): roll back every new transaction from that file started in the current import run; report that file as failed; do not leave a partially committed set from that file. Row-level validation outcomes that finish normally are not an unexpected stop (valid rows may still be stored alongside reported failed rows). Other files in the same session that already completed successfully keep their imported transactions.
- File exceeds v1 per-file limits (10 MiB or 50,000 data rows): reject that file entirely with no transactions stored; user sees a plain-language limit explanation citing the cap breached; other files in the same session that are within limits still import independently.
- User leaves the import flow or starts another import: prior run outcome is not recalled from storage; only transactions already stored remain visible in the ledger. Retrying a failed or partial file requires a new one-shot import with the file selected again.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST allow a user to upload one or more Monzo-format CSV statement files in a single session and associate all accepted data with that user's single Monzo account for v1.
- **FR-002**: The system MUST validate each file against the accepted Monzo CSV layout before treating rows as transactions and MUST reject unsupported formats and non-Monzo layouts without storing transaction data from that file. When required Monzo column headers are missing, the rejection message for that file MUST name the missing headers in plain language (and MAY state that the file is not a supported Monzo export). Extra columns that are not part of the accepted layout do not by themselves cause rejection. In a multi-file upload session, failure of one file's layout validation MUST NOT prevent import of other files in the same session that pass validation; layout rejection messages MUST appear in that file's section of the import outcome per FR-007.
- **FR-003**: The system MUST map accepted Monzo columns into a normalised transaction record containing at minimum: transaction date, amount, currency, payment type, payee or name, description or notes, and source transaction identifier when present in the file.
- **FR-004**: The system MUST preserve missing optional field values as explicitly empty rather than inventing payee, category, or reference data not present in the source row.
- **FR-005**: The system MUST de-duplicate transactions that appear in more than one uploaded file for the same user account so each real-world transaction is stored at most once. Within a single file, when multiple rows share the same source transaction identifier, the system MUST import the first row in file order and MUST skip subsequent rows with that identifier as duplicates with a stated reason. Within a single upload session containing multiple files, the system MUST process files in the order the user selected for the batch when determining which row is first. When a duplicate is recognised, the system MUST retain the first successfully imported record unchanged, MUST NOT replace stored fields with data from later uploads, and MUST count the later row as a skipped duplicate in the import outcome. If the duplicate is recognised because the transaction was already accepted from an earlier file in the same multi-file session, the row message under the later file MUST name that earlier file. When the source transaction identifier is absent, the system MUST treat rows as duplicates only if posting date, amount, and payee or name match exactly one existing stored transaction; if zero candidates match, the system MUST import the row as a new transaction; if more than one candidate exists, the system MUST import the row as a new transaction, MUST NOT auto-select a duplicate, and MUST report an ambiguity warning with a stated reason in the import outcome (not as a failed row).
- **FR-006**: The system MUST persist imported transactions and the user's account association so later uploads in new sessions continue the same account history without requiring re-upload of prior files.
- **FR-007**: The system MUST produce an import outcome summary for each session and MUST surface row-level error messages users can act on. The session-level header MUST show four totals: total data rows processed across all files in the session, net new transactions stored in this session, skipped duplicates, and failed rows. Per-file sections MUST use the same four count types scoped to that file (rows processed in the file, rows from that file that resulted in a newly stored transaction this session, duplicate skips attributable to that file, and failed rows in that file). Session roll-up totals MUST equal the sum of the matching per-file counts for duplicates skipped and failed rows; net new stored at session level MUST equal the sum of per-file accepted counts; total rows processed at session level MUST equal the sum of per-file rows processed. When a session contains more than one file, the outcome MUST group row-level messages (failed rows, skipped duplicates, ambiguity warnings) and file-level rejection explanations under each file, identified by the file name the user selected. For skipped duplicates, failed rows, and ambiguity warnings within a file, the default presentation MUST collapse rows that share the same stated reason into one summary line that includes the row count and the shared explanation; the user MUST be able to expand that summary to see every affected row as individual lines on the import outcome screen shown when that upload session completes. Rows that share the same reason category but differ in stated detail (for example duplicate skips naming different earlier files in the session) MUST appear as separate summary groups. File-level rejections (layout, limits, unexpected stop, account conflict) remain single file-level messages and are not row groups. The import outcome (counts, groups, and expandable row detail) is ephemeral: presented for the current one-shot import run only and not stored for later retrieval; there is no import history or resume. To retry a failed file, the user starts a new import and selects the file again. The system MUST NOT repeat the same file-specific or row-specific explanation in a separate session-wide message list; session-wide lines are only for outcomes that genuinely apply to the whole session. Rows imported despite multiple fallback de-duplication candidates MUST appear in the outcome as accepted with an ambiguity warning and stated reason under the originating file, not in the failed-row count.
- **FR-008**: The system MUST NOT silently drop transaction rows; any row not imported MUST be accounted for in the reported errors or duplicate handling with a stated reason under the originating file per FR-007. Collapsed summary groups MUST reconcile with per-file duplicate and failed-row counts (every non-imported row appears in exactly one group or individual line). When the user expands a summary group, each row line MUST be present with the same stated reason as the group and MUST identify the row with its 1-based data row number in the source file (header row not counted), posting date, amount, and payee or name as read from that row. When a row fails because a mapped Monzo field cannot be parsed or fails field validation, the row message MUST name the column or logical field and describe the problem in plain language (for example that a date or amount is invalid).
- **FR-009**: The system MUST allow uploads ranging from a single month through multiple years in one session and MUST NOT require a minimum history length before first successful import. For v1, a single CSV file MUST NOT exceed **10 MiB** on disk or **50,000** data rows (the header row does not count toward the row cap). When a file exceeds either limit, the system MUST reject that entire file with zero transactions stored, MUST provide a plain-language explanation citing the applicable limit(s), and MUST NOT import a subset of rows from that file. In a multi-file session, exceeding limits on one file MUST NOT prevent import of other files that are within limits.
- **FR-010**: The system MUST reject or block uploads that would associate a second Monzo account with the same user in v1, with a clear explanation. When the accepted Monzo export contains account identity that conflicts with the user's established association, the system MUST block that file with zero new transactions stored and MUST NOT proceed on user override or confirmation in v1. When the export contains no account identity field, the system MUST accept the upload after successful layout and row validation, MUST establish the Monzo account association on the user's first successful import in v1, and MUST NOT require a separate confirmation step before storing transactions solely because identity is absent from the file.
- **FR-011**: The system MUST reject individual rows whose currency is not GBP without rejecting the remainder of an otherwise valid Monzo-format file; each such row MUST appear in the failed-row report with a stated reason and MUST NOT be stored or converted to GBP.
- **FR-012**: After successful parsing, the system MUST NOT persist raw uploaded CSV file content. The only durable artefacts from an import run are normalised transactions accepted during that run (and account association per FR-006). The system MUST NOT persist import-session records, batch file lists, count roll-ups, grouped summaries, or per-row outcome messages after the one-shot import completes. Outcome detail is shown on the import outcome for that run per FR-007 and FR-008, then discarded with the ephemeral processing context.
- **FR-013**: When import of a file stops unexpectedly before that file completes, the system MUST roll back all new transactions from that file started in the current import run, MUST report that file as failed with a plain-language reason, and MUST NOT leave a partially committed transaction set from that file. Completed row-level validation with reported failed rows is not an unexpected stop. In a multi-file session, the system MUST NOT roll back transactions from other files that had already finished successfully before the unexpected stop.

*Explicitly deferred to later slices (not in this feature): automatic detection of recurring income or expenses, assignment to budget categories or bank pots, and any financial insight reports.*

*Product FR-4 (multi-account and other banks) remains out of scope for v1 and is not required here beyond validation and rejection described in FR-002 and FR-010.*

### Key Entities *(include if feature involves data)*

- **Monzo account association**: The single Monzo bank account linked to a user for v1; established on first successful import and enforced on subsequent uploads when account identity appears in exports. Exports without account identity rely on the upload succeeding under FR-010 without an extra confirmation step. Conflicting account identity in a later export blocks the upload; v1 does not allow confirming past a clear conflict.
- **Statement upload (ephemeral)**: A one-shot user action: select one or more CSV files and run import once. File content and per-file validation progress exist only in ephemeral processing context for that run; nothing about the batch is stored after the run finishes except any transactions accepted into the ledger.
- **Imported transaction**: A normalised ledger line derived from a Monzo CSV row, including source identifiers for de-duplication and audit. Persisted; survives after the import run ends.
- **Import result (ephemeral)**: User-visible outcome for the current run only (header counts, per-file sections, grouped row summaries with optional expansion, and file-level messages). Not persisted; not available after the user leaves the import flow.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In acceptance testing with real Monzo CSV samples, 100% of valid data rows in a file either appear as imported transactions or are listed in the duplicate or error report with a stated reason (zero unexplained omissions).
- **SC-002**: When testers upload two files sharing at least 50 overlapping transactions, at least 99% of overlapping transactions are stored exactly once (duplicates not duplicated in stored history).
- **SC-003**: When testers upload a deliberately non-Monzo or wrong-layout CSV, 100% of test cases result in zero stored transactions from that file and a user-visible rejection reason within the same session.
- **SC-004**: At least 90% of moderated usability test participants can complete a first-time upload of one month of Monzo CSV and state how many transactions were imported without investigator assistance.
- **SC-005**: Import outcome for a typical single-month file (fewer than 500 rows) is available to the user within a time they perceive as immediate under normal use (under 30 seconds end-to-end in moderated tests).

## Assumptions

- Users obtain CSV exports from Monzo themselves; the app does not connect to banks live in v1.
- The accepted Monzo CSV column layout is fixed for v1 based on validated real exports; if Monzo changes export format or a file lacks required headers, users will see layout rejection with named missing headers (whole file) or row-level parse errors rather than silent mis-mapping.
- GBP is the operating currency for v1; non-GBP rows are rare edge cases rejected at row level with reporting, not silent conversion or whole-file rejection.
- Epic E1 delivers authenticated or local-only storage context so uploaded files and transactions are only accessible to the owning user.
- Monzo CSV exports may omit account identity; association is implied by successful import until a conflicting identity appears in a later file.
- De-duplication primarily relies on Monzo-provided transaction identifiers when present; when identifiers are absent, matching uses posting date, amount, and payee or name; exactly one candidate is treated as a duplicate, zero candidates import as new, and multiple candidates import as new with an ambiguity warning rather than guessing which stored row matches.
- This slice persists normalised transactions and account association only, not raw CSV, import-session records, or outcome detail after a run completes; pattern detection and budgeting consume stored transactions in separate features.
- A file that aborts unexpectedly leaves no new transactions from that file in storage; partial row success applies only when processing completes and reports per-row outcomes.
- V1 per-file limits are **10 MiB** and **50,000** data rows (header excluded), enforced before row import; over-limit files are rejected whole-file with no partial import, consistent with product data-lifecycle acceptance.