# Roadmap: Potsure v1 programme

Potsure v1 is too large for one Spec Kit specify/plan/tasks/implement cycle. This programme roadmap names the epics, their order, and what MVP means. Each epic has its own spec-of-specs roadmap. Product intent lives in [docs/product-specification.md](docs/product-specification.md). Short orientation lives in [GOALS.md](GOALS.md) and [SCOPE.md](SCOPE.md).

**Status legend:** planned · in-progress · done

## Source of truth

Use, in this order, for what the app should do:

1. [docs/product-specification.md](docs/product-specification.md)
2. [GOALS.md](GOALS.md) and [SCOPE.md](SCOPE.md)
3. This file and each `specs/<epic>/roadmap.md` for how the work is sliced
4. [.specify/memory/constitution.md](.specify/memory/constitution.md) for non-negotiable engineering mandates (version **1.0.0**)

Do not use the current codebase or [plan/FEEDBACK.md](plan/FEEDBACK.md) to decide product behaviour.

Where the constitution and [docs/product-specification.md](docs/product-specification.md) disagree on product behaviour, the product specification wins until the constitution is formally amended for product constraints.

## Programme epics

| ID | Epic | Intent | Roadmap | Depends on | Status |
|----|------|--------|---------|------------|--------|
| E1 | Platform and trust | Safe local-only and hosted use, isolation, export and deletion | [specs/platform-trust/roadmap.md](specs/platform-trust/roadmap.md) | - | in-progress |
| E2 | Statement import | Trustworthy Monzo CSV ingest for one account | [specs/statement-import/roadmap.md](specs/statement-import/roadmap.md) | E1 | done |
| E3 | Discover and categorise | Suggest recurring income and expenses; user confirms and assigns categories | [specs/discover-categorise/roadmap.md](specs/discover-categorise/roadmap.md) | E2 | planned |
| E4 | Budget and pots | Choose 50/30/20 or 75/15/10, set period budgeted income, optional pots, record funding | [specs/budget-pots/roadmap.md](specs/budget-pots/roadmap.md) | E1 | planned |
| E5 | Insights | Category health, shortfall, limiting category, balance yes/no, runway warnings, recurring summary | [specs/insights/roadmap.md](specs/insights/roadmap.md) | E3, E4 | planned |

```mermaid
flowchart TD
  E1[E1 Platform and trust]
  E2[E2 Statement import]
  E3[E3 Discover and categorise]
  E4[E4 Budget and pots]
  E5[E5 Insights]

  E1 --> E2
  E1 --> E4
  E2 --> E3
  E3 --> E5
  E4 --> E5
```

## MVP demo path

This is a demo path, not full v1 acceptance:

E1 local-only, then E2 upload, then E4 preset and period income, then E3 confirm a few recurring items, then E5 category health and budget balance.

Out of first roadmaps unless later promoted: FR-22 trend view (Could); other banks and multi-account (out of v1); live bank feeds.

## Specifying each slice

1. Confirm [.specify/memory/constitution.md](.specify/memory/constitution.md) is current for the slice (amend only when mandates change).
2. Pick the next roadmap entry whose dependencies are already done, or have none.
3. Run `/speckit-specify` for that slice only. Keep epic folders unnumbered so Spec Kit sequential numbering can start at `001`.
4. Each sub-spec `spec.md` opens with: `**Input**: Parent roadmap: specs/<epic>/roadmap.md → entry **<ID>**.`
5. After the sub-spec exists, set the epic roadmap `Sub-spec` column to that feature directory and update `Status`.

Roadmap IDs stay immutable once a sub-spec references them.

## Original product intent

Later drafts drifted from the approved specification. The intended product remains:

| Topic | Intended product |
|-------|------------------|
| Budget period | User chooses a period; allocations come from budgeted income for that period; PeriodSummary has start and end |
| Hosted sign-in | Passkey registration and sign-in are mandatory for hosted v1 |
| One-off categorisation | FR-12 is Should |
| First-run time | NFR-3 is under 10 minutes |
| Browser journeys | Constitution II requires Playwright for behaviour-affecting UI changes; import slice sets the `/import` pattern |
| Persistence | Application user state uses the document store (see [docs/deployment-storage.md](docs/deployment-storage.md)); decide per-slice storage details in `/speckit-plan` |
