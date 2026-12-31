# Quickstart: Validate Monzo CSV ingest

**Feature**: `001-monzo-csv-ingest` | **Date**: 2026-12-30

Runnable checks to confirm ingest behaviour end-to-end. Implementation details live in `tasks.md` after `/speckit-tasks`.

## Prerequisites

- .NET 10 SDK (`global.json`)
- Repository built: `dotnet build Potsure.slnx -c Release -warnaserror`

## 1. Golden parsing (no host)

Verifies layout mapping, GBP rules, and fixtures per [contracts/monzo-csv-layout.md](./contracts/monzo-csv-layout.md).

```bash
dotnet test tests/Potsure.Statements.Tests/Potsure.Statements.Tests.csproj -c Release --filter "FullyQualifiedName~Monzo"
```

**Expected**: All tests pass; failures indicate parser or validator regressions.

## 2. Import pipeline (Infrastructure)

Verifies de-duplication, persistence, multi-file ordering, and **returned** outcome DTOs (not reload of import-session entities per FR-012).

```bash
dotnet test tests/Potsure.Infrastructure.Tests/Potsure.Infrastructure.Tests.csproj -c Release --filter "FullyQualifiedName~Import"
```

**Expected**: Tests such as `OverlappingImportsThroughStatementImportService_DedupeAndPreserveManualOverride` pass. Session tests assert on `StatementImportSessionResult` invariants and stored **transaction** counts; they MUST NOT require persisted outcome JSON after import completes.

## 3. Interactive upload (AppHost)

1. Start the distributed app from `src/Potsure.AppHost` (Aspire dashboard).
2. Open the web resource URL and navigate to **Import** (`/import`).
3. Upload `tests/Potsure.Statements.Tests/Fixtures/monzo-golden-valid.csv`.
4. Confirm the outcome header shows rows processed, net new stored, duplicates skipped, and failed rows (four metrics).
5. Upload the same file again.

**Expected**: Second upload reports duplicates skipped, stored transaction count unchanged.

6. Navigate away from Import and return.

**Expected**: Prior run outcome is not shown; ledger transactions remain (FR-012).

## 4. Negative layout

Upload `tests/Potsure.Statements.Tests/Fixtures/not-monzo-layout.csv` via `/import`.

**Expected**: Zero transactions stored; per-file message names missing required Monzo headers where applicable.

## 5. Multi-file run

1. Select two fixtures in order: `monzo-golden-valid.csv` then `monzo-golden-dedupe-fallback.csv`.
2. Complete import.

**Expected**: Session totals reconcile with per-file sections; combined history in ledger; duplicate groups expandable with row number, date, amount, and payee/name on expanded lines.

## 6. Playwright import journey (constitution II)

Two tiers:

| Tier | Project | Filter | Persistence |
|------|---------|--------|-------------|
| Fast UI smoke | `tests/Potsure.Web.Tests` | `Category=Playwright` | File stores via `WebApplicationFactory` (not AppHost blob) |
| Aspire E2E | `tests/Potsure.AppHost.Tests` | `Category=AspireE2E` | Real AppHost, Azurite `userdata`, `AddAzureBlobContainerClient` |

```bash
dotnet test tests/Potsure.Web.Tests/Potsure.Web.Tests.csproj -c Release --filter "Category=Playwright"
dotnet test tests/Potsure.AppHost.Tests/Potsure.AppHost.Tests.csproj -c Release --filter "Category=AspireE2E"
```

Opt out locally when Docker or browsers are unavailable: `POTSURE_SKIP_PLAYWRIGHT=1`, `POTSURE_SKIP_ASPIRE_E2E=1`.

**Expected**: First-time `/import` upload passes in both tiers; SC-005 timing assertion completes within 30 seconds (60 seconds in CI for Aspire E2E). Section **3** remains the manual AppHost dashboard check.

## 7. Success criteria spot checks

| ID | Check |
|----|--------|
| SC-001 | Every valid row accounted for in accepted, duplicate, or failed groups |
| SC-002 | Re-upload overlapping IDs: single stored copy |
| SC-003 | Non-Monzo fixture: zero rows stored |
| SC-005 | Single-month file completes in under 30 seconds on developer hardware |

## References

- [spec.md](./spec.md) - functional requirements
- [data-model.md](./data-model.md) - durable vs ephemeral model
- [contracts/statement-import-outcome.md](./contracts/statement-import-outcome.md) - outcome shape