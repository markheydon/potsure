# Roadmap: Statement import

Trustworthy Monzo CSV ingest for one account. Parent programme: [ROADMAP.md](../../ROADMAP.md) epic **E2**. Product source: [docs/product-specification.md](../../docs/product-specification.md) section 9.1, FR-1 to FR-5.

**Status legend**: planned · in-progress · done

| ID | Sub-feature | Intent | Scope boundary | Depends on | Status | Sub-spec |
|----|-------------|--------|----------------|------------|--------|----------|
| E2-R1 | Monzo CSV ingest | Upload one or more Monzo CSVs for one account; map fields; de-dupe; reject other banks and wrong accounts; never silently drop rows | In: FR-1 to FR-5. Deferred: detection and reports | E1 | in-progress | [specs/001-monzo-csv-ingest/spec.md](../001-monzo-csv-ingest/spec.md) |

One slice is enough unless `/speckit-specify` later proves it too large.
