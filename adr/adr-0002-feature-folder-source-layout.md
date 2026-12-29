---
title: "ADR-0002: Feature-folder source layout"
status: "Accepted"
date: "2026-12-29"
authors: "Potsure maintainers"
tags: ["architecture", "structure", "blazor"]
supersedes: ""
superseded_by: ""
---

# ADR-0002: Feature-folder source layout

## Status

**Accepted**

## Context

Potsure v1 spans statement import, budget planning, recurrence review, reports, export, and privacy workflows. The programme roadmap slices work by epic (platform trust, import, discover and categorise, budget and pots, insights). Contributors need to find orchestration and UI for the same capability without hunting across flat folder trees.

Domain logic must stay in I/O-free assemblies (`Potsure.Budgeting`, `Potsure.Statements`, `Potsure.Recurrence`, `Potsure.Reporting`). The Blazor host and `Potsure.Infrastructure` coordinate persistence, tenancy, and feature workflows. Layout rules must keep those boundaries visible as the codebase grows.

## Decision

1. **Organise `Potsure.Infrastructure` and `Potsure.Web` by product capability** using parallel `Features/{Name}/` folders where orchestration and UI map 1:1 (Import, Plan, Recurrence, Reports). Infrastructure **`Features/Export/`** and **`Deletion/`** back Web **`Features/Privacy/`** (export and permanent deletion UI); there is no separate Infrastructure `Features/Privacy/` folder.
2. **Reserve `Potsure.Web/Components/` for app shell only**: layout, shared product wrappers (`Potsure*`), home and error routes, and ASP.NET Core Identity **`Account/`** (template-shaped). Routable product pages live under **`Features/{Name}/Pages/`**; feature-local components under **`Features/{Name}/Components/`**.
3. **Keep cross-cutting code outside feature folders**: Infrastructure **`Persistence/`**, **`Tenancy/`**, root **`DependencyInjection.cs`**; Web **`Configuration/`**, **`Services/`**, **`Security/`**, **`Telemetry/`**, **`Tenancy/`**, **`Resources/`**. EF entities and migrations stay in **`Potsure.Data`**.
4. **Use namespaces that match folders**: `Potsure.Infrastructure.Features.{FeatureName}` and `Potsure.Web.Features.{Name}.Pages` (or `.Components`). Project-wide Razor `@using` directives live in Web root **`_Imports.razor`**.
5. **Adopt incrementally** across projects: new work follows this layout; legacy paths are moved when a slice touches them, not in one big-bang rename.

## Consequences

### Positive

- **POS-001**: Epic and roadmap language align with on-disk folders, which speeds navigation for humans and agents.
- **POS-002**: Clear split between shell or identity UI and product features reduces accidental coupling in `Components/`.
- **POS-003**: Infrastructure and Web feature names stay paired, which makes orchestration boundaries obvious at code review.

### Negative

- **NEG-001**: Some features (Privacy) span multiple Infrastructure folders, which requires reading this ADR or `CONVENTIONS.md` once.
- **NEG-002**: Incremental adoption means temporary inconsistency until older paths are migrated.
- **NEG-003**: Strict folder rules add ceremony for very small one-off pages (still prefer the nearest feature folder).

## Alternatives Considered

### Layer-first layout (Controllers / Services / Views style)

- **ALT-001**: **Description**: Group all pages, all services, and all repositories in separate top-level directories.
- **ALT-002**: **Rejection Reason**: Cross-cutting changes touch many unrelated features; epic-sized work does not stay co-located.

### Single `Features/` project

- **ALT-003**: **Description**: Merge Web and Infrastructure orchestration into one assembly with shared feature folders.
- **ALT-004**: **Rejection Reason**: Blurs the host boundary, complicates testing of pure orchestration, and fights Aspire and DI composition in `Potsure.Web`.

### Mirror every Web feature in Infrastructure including Privacy

- **ALT-005**: **Description**: Add `Features/Privacy/` under Infrastructure for export and deletion.
- **ALT-006**: **Rejection Reason**: Export and deletion are distinct bounded operations (`Export/`, `Deletion/`); a Privacy folder would duplicate or obscure existing names.

## Implementation Notes

- **IMP-001**: Document folder rules in [CONVENTIONS.md](../CONVENTIONS.md) (Project Structure) and per-project README files under `src/Potsure.Web/` and `src/Potsure.Infrastructure/`.
- **IMP-002**: New `@page` components and feature-specific Razor belong under `Features/`; only shell and `Potsure*` wrappers use `Components/`.
- **IMP-003**: Success is that contributors can place new import, plan, recurrence, report, and privacy UI without ADR debate, and namespaces match paths in review.

## References

- **REF-001**: [CONVENTIONS.md](../CONVENTIONS.md) (Project Structure)
- **REF-002**: [src/Potsure.Web/README.md](../src/Potsure.Web/README.md)
- **REF-003**: [src/Potsure.Infrastructure/README.md](../src/Potsure.Infrastructure/README.md)
- **REF-004**: [ROADMAP.md](../ROADMAP.md) (programme epics)