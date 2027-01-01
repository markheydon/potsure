# Roadmap: Discover and categorise

Suggest recurring income and expenses; the user confirms and assigns categories. Parent programme: [ROADMAP.md](../../ROADMAP.md) epic **E3**. Product source: [docs/product-specification.md](../../docs/product-specification.md) section 9.2, G2, FR-6 to FR-12.

**Status legend**: planned · in-progress · done

| ID | Sub-feature | Intent | Scope boundary | Depends on | Status | Sub-spec |
|----|-------------|--------|----------------|------------|--------|----------|
| E3-R1 | Detect recurring patterns | Suggest recurring income and expenses; cadence; fixed vs variable; three-month history recommended, one-month onboarding allowed | In: FR-6 to FR-8 | E2 | in-progress | [002-detect-recurring-patterns](../002-detect-recurring-patterns/spec.md) |
| E3-R2 | Confirm and assign | Confirm, merge, split, reject; assign expenses to Needs / Wants / Savings & Debt; income sources and splits | In: FR-9, FR-10 | E3-R1 | planned | - |
| E3-R3 | Remember corrections | Re-upload auto-categorises known payees | In: FR-11 | E3-R2 | planned | - |
| E3-R4 | One-off categorisation | Assign genuine one-offs as actual-only; keep uncategorised visible | In: FR-12 Should. Not a v1 Must unless later promoted | E3-R2 | planned | - |
