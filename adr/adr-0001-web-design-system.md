---
title: "ADR-0001: Web design system and UI kit"
status: "Accepted"
date: "2026-12-29"
authors: "Potsure maintainers"
tags: ["architecture", "ui", "blazor"]
supersedes: ""
superseded_by: ""
---

# ADR-0001: Web design system and UI kit

## Status

**Accepted**

## Context

Potsure v1 delivers a responsive web application for phones, tablets, and computers. Native mobile and desktop clients are out of scope for v1 but may follow later. The web has no single platform design language, so the product needs its own visual identity rather than adopting a component library look as the brand.

The product specification (NFR-8) requires a responsive, keyboard-navigable, WCAG-aware UI. House UI intent is BlazorBlueprint (`Bb*`) components, Lucide icons, and included chart components, with light and dark contrast checked on key journeys.

Domain logic lives in I/O-free libraries (`Potsure.Budgeting`, `Potsure.Statements`, `Potsure.Recurrence`, `Potsure.Reporting`) with orchestration in `Potsure.Infrastructure`. Presentation must not pull domain code into UI-only packages or duplicate frameworks.

## Decision

1. **Potsure owns the web visual identity** through CSS design tokens (brand and product semantics) and a thin set of app-specific Razor wrappers under `Potsure.Web/Components/Shared/` (`Potsure*` prefix).
2. **BlazorBlueprint remains the web implementation kit** for generic controls (buttons, forms, tables, dialogs, toasts, charts). Pages compose `Bb*` directly except where product meaning warrants a wrapper (money, budget category, under/over, shared page chrome).
3. **Do not add a separate `Potsure.Ui` NuGet or shared UI project** while only `Potsure.Web` exists. Avoid building a second UI framework.
4. **Future native clients** (if added) will use platform-native UI and conventions while reusing domain and infrastructure libraries. They will map equivalent token *meanings* (categories, under/over) locally; they will not reference the web CSS or Blazor components.

## Consequences

### Positive

- **POS-001**: Clear separation between reusable engineering (BlazorBlueprint behaviour) and Potsure branding (tokens and `Potsure*` components).
- **POS-002**: Domain assemblies stay host-agnostic, which supports a later multi-client strategy without refactoring budgeting or import logic.
- **POS-003**: Accessibility and overlay behaviour inherit from BlazorBlueprint primitives while product semantics stay explicit in wrappers and tokens.

### Negative

- **NEG-001**: Some duplication of visual rules in CSS tokens and Razor wrappers must be kept in sync manually.
- **NEG-002**: Contributors must learn when to use `Bb*` versus `Potsure*` (documented in `CONVENTIONS.md` and `docs/design-system.md`).
- **NEG-003**: A future native client requires a separate design pass; token files are web-oriented (CSS), not a cross-platform design-token export.

## Alternatives Considered

### Ship BlazorBlueprint default theme only

- **ALT-001**: **Description**: Use stock shadcn-style variables with no Potsure product tokens or wrappers.
- **ALT-002**: **Rejection Reason**: Reports and plans rely on Needs / Wants / Savings & Debt and under/over meaning; anonymous greys and chart colours do not carry product semantics and weaken scanability.

### Extract a shared `Potsure.Ui` library now

- **ALT-003**: **Description**: Publish Razor components and styles as a reusable package for future apps.
- **ALT-004**: **Rejection Reason**: No second consumer exists; violates proportionality and adds versioning burden before v1 ships.

### Replace BlazorBlueprint with another component stack

- **ALT-005**: **Description**: Adopt a different Blazor UI library or raw Tailwind-only pages.
- **ALT-006**: **Rejection Reason**: Product spec and existing implementation already standardise on BlazorBlueprint; migration would not improve domain boundaries.

## Implementation Notes

- **IMP-001**: Theme file at `wwwroot/styles/themes/potsure.css` (Sunset-derived brand) extends BlazorBlueprint CSS variables and adds product variables (`--needs`, `--wants`, `--savings-debt`, `--under`, `--over`, planned/actual chart aliases).
- **IMP-002**: Expand `CONVENTIONS.md` Web UI section; add explanation in `docs/design-system.md`.
- **IMP-003**: Success is consistent token use on key journeys, wrappers used for money/category/under-over, and unchanged functional behaviour verified by existing tests plus manual light/dark checks.

## References

- **REF-001**: [docs/product-specification.md](../docs/product-specification.md) (NFR-8, house UI intent)
- **REF-002**: [CONVENTIONS.md](../CONVENTIONS.md) (Web UI)
- **REF-003**: [docs/design-system.md](../docs/design-system.md)
- **REF-004**: BlazorBlueprint documentation (https://blazorblueprintui.com/llms.txt)