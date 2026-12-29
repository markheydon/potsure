# Contract: Monzo CSV layout (v1)

**Consumers**: `Potsure.Statements` parser and layout validator  
**Producers**: Monzo bank CSV export (user download)

## Required headers

Header row must include these names exactly (case-sensitive):

| Logical field | CSV header name |
|---------------|-----------------|
| Transaction date | `Date` |
| Payment type | `Type` |
| Payee or name | `Name` |
| Amount | `Amount` |
| Currency | `Currency` |

If any required header is missing, the file is **not** a supported Monzo layout. Reject the entire file with no transactions stored.

## Optional headers

When present, map as follows:

| Logical field | CSV header name | Parsing rules |
|---------------|-----------------|---------------|
| Time of day | `Time` | `HH:mm:ss`, invariant culture |
| Source transaction ID | `Transaction ID` | Trimmed string; empty treated as absent |
| Description or notes | `Description` | Trimmed; may be empty |
| Money out | `Money Out` | Decimal, invariant; optional |
| Money in | `Money In` | Decimal, invariant; optional |

Other columns (for example `Emoji`, `Category`, `Notes and #tags`) may appear and are ignored in v1.

## Row rules

| Rule | Behaviour |
|------|-----------|
| Date | `dd/MM/yyyy` |
| Currency | Must be `GBP`; non-GBP rows rejected individually |
| Amount | Decimal string, invariant culture |
| Empty file | Header missing or no data rows: no transactions; user-visible message |
| Duplicate transaction ID in file | First row wins; later rows reported as duplicates |

## Account identity

Standard Monzo CSV exports validated in-repo do **not** include a dedicated account identifier column. Account association is established on first successful import. If a future column or metadata supplies a fingerprint, it must be documented here before use; conflicting fingerprint blocks the file.

## Limits (v1)

| Limit | Value |
|-------|-------|
| Maximum file size | 10 MiB |
| Maximum data rows | 50 000 per file |

Exceeding either limit rejects the entire file with a plain-language message referencing the limit.

## Golden fixtures

Reference files (no real account data):

- `tests/Potsure.Statements.Tests/Fixtures/monzo-golden-valid.csv`
- `tests/Potsure.Statements.Tests/Fixtures/monzo-golden-dedupe-fallback.csv`
- `tests/Potsure.Statements.Tests/Fixtures/monzo-non-gbp-row.csv`
- `tests/Potsure.Statements.Tests/Fixtures/not-monzo-layout.csv`