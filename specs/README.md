# Feature specifications

Programme roadmap: [ROADMAP.md](../ROADMAP.md).

Product specification: [docs/product-specification.md](../docs/product-specification.md).

Epic roadmaps (unnumbered, so Spec Kit sequential feature numbering can start at `001`):

| Epic | Roadmap |
|------|---------|
| Platform and trust | [platform-trust/roadmap.md](platform-trust/roadmap.md) |
| Statement import | [statement-import/roadmap.md](statement-import/roadmap.md) |
| Discover and categorise | [discover-categorise/roadmap.md](discover-categorise/roadmap.md) |
| Budget and pots | [budget-pots/roadmap.md](budget-pots/roadmap.md) |
| Insights | [insights/roadmap.md](insights/roadmap.md) |

Each later `/speckit-specify` run creates a numbered feature directory such as `specs/001-<short-name>/` and links it from the matching epic roadmap entry.

## Numbered features

| Directory | Epic slice | Verification |
|-----------|------------|--------------|
| [001-monzo-csv-ingest/](001-monzo-csv-ingest/) | E2-R1 Monzo CSV ingest | [quickstart.md](001-monzo-csv-ingest/quickstart.md) (tests, AppHost `userdata`, Playwright `/import`) |

When a slice is complete, clear or repoint `.specify/feature.json` before starting the next `/speckit-specify` run.
