# Roadmap: Platform and trust

Safe local-only and hosted use, isolation, export and deletion. Parent programme: [ROADMAP.md](../../ROADMAP.md) epic **E1**. Product source: [docs/product-specification.md](../../docs/product-specification.md) sections 9.5 and 12, G6, FR-23 to FR-27.

**Status legend**: planned · in-progress · done

| ID | Sub-feature | Intent | Scope boundary | Depends on | Status | Sub-spec |
|----|-------------|--------|----------------|------------|--------|----------|
| E1-R1 | Local-only mode | Account-free single-user use that is not network-exposed | In: FR-27. Deferred: hosted auth (E1-R2) | - | in-progress | - |
| E1-R2 | Hosted accounts and isolation | Authenticated hosted access with passkey registration and sign-in; each user sees only their data | In: FR-24, FR-25, section 12. Passkeys are mandatory for hosted v1 | E1-R1 | planned | - |
| E1-R3 | Export and deletion | Export plan and stored transactions; permanently delete user data | In: FR-23, FR-26. Full demo needs stored data from later epics | E1-R1 | planned | - |
