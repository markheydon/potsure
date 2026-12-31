# Potsure documentation

**Audience:** Operators, contributors, and reviewers who need detail beyond [README.md](../README.md).

| Document | Type | Summary |
|----------|------|---------|
| [product-specification.md](product-specification.md) | Reference | Captured v1 product behaviour, FR/NFR tables, acceptance intent |
| [design-system.md](design-system.md) | Explanation | Web tokens, BlazorBlueprint versus `Potsure*` wrappers ([ADR-0001](../adr/adr-0001-web-design-system.md)) |
| [dev-container.md](dev-container.md) | How-to | Reopen the repo in the Dev Container; HTTPS dev certificates |
| [local-only-mode.md](local-only-mode.md) | Explanation | Single-user, no Identity, loopback binding |
| [self-host.md](self-host.md) | How-to | Hosted versus local-only deployment modes and operator checklists |
| [deployment-storage.md](deployment-storage.md) | Reference | Blob `userdata` container, Azurite, document `schemaVersion`, AppHost test coverage |
| [deployment-database.md](deployment-database.md) | Explanation | Pointer: application data is not on Azure SQL / EF migrations |
| [encryption.md](encryption.md) | How-to | Encryption verification checklist for hosted deployments |

Contributor verification for the shipped Monzo import slice: [specs/001-monzo-csv-ingest/quickstart.md](../specs/001-monzo-csv-ingest/quickstart.md).

Orientation and boundaries: [GOALS.md](../GOALS.md), [SCOPE.md](../SCOPE.md), [ROADMAP.md](../ROADMAP.md). Coding and layout: [CONVENTIONS.md](../CONVENTIONS.md). Architectural decisions: [adr/README.md](../adr/README.md).