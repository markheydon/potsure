# Roadmap: Insights

First-class reports after statements are processed. Parent programme: [ROADMAP.md](../../ROADMAP.md) epic **E5**. Product source: [docs/product-specification.md](../../docs/product-specification.md) sections 7 and 9.4, G3 to G5, FR-16 to FR-23.

**Status legend**: planned · in-progress · done

| ID | Sub-feature | Intent | Scope boundary | Depends on | Status | Sub-spec |
|----|-------------|--------|----------------|------------|--------|----------|
| E5-R1 | Category health | For the selected period: planned, actual, under/over per category; optional pot detail | In: FR-16; G3. This is planned vs actual from recorded data | E3, E4 | planned | - |
| E5-R2 | Income shortfall and limiting category | Required income per category, overall shortfall, which category drives the ratio shortfall | In: FR-17, FR-18; G4 partial | E5-R1 | planned | - |
| E5-R3 | Budget balance | Yes/no and monetary gap: does income vs outgoings fit the chosen ratio? | In: FR-19; G5 | E5-R2 | planned | - |
| E5-R4 | Shortfall alerts | Warn when a category may run short in the period or look-ahead (default three months) | In: FR-20; G4 | E5-R1 | planned | - |
| E5-R5 | Recurring summary | Confirmed recurring income and expenses, assignments, income splits; suggestions kept separate | In: section 9.4 recurring summary | E3 | planned | - |
| E5-R6 | Spend breakdown | Transactions driving actual spend per category | In: FR-21 Should | E5-R1 | planned | - |

FR-22 trend view is Could and is omitted from this MVP roadmap unless later promoted.
