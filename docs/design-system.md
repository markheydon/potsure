# Potsure web design system

**Document type:** Explanation  
**Audience:** Contributors working on `Potsure.Web`  
**Related:** [ADR-0001: Web design system and UI kit](../adr/adr-0001-web-design-system.md), [CONVENTIONS.md](../CONVENTIONS.md), [docs index](./README.md)

Potsure treats the web as its own platform: the app has a distinct visual identity while using BlazorBlueprint for generic component behaviour. This document explains how those layers fit together.

## Layers

| Layer | Responsibility | Where it lives |
|-------|----------------|----------------|
| Implementation kit | Buttons, forms, tables, dialogs, charts, focus, ARIA on primitives | BlazorBlueprint (`Bb*`) NuGet packages |
| Brand tokens | Colours, radius, light/dark surfaces, sidebar chrome | `wwwroot/styles/themes/potsure.css` |
| Product tokens | Needs, Wants, Savings & debt, under/over, planned vs actual chart colours | Same theme file (`--needs`, `--wants`, and related variables) |
| Product components | Money, category labels, under/over display, page chrome | `Components/Shared/Potsure*.razor` |

Do not wrap every `Bb*` control. Wrap only where Potsure meaning should stay consistent (sterling formatting, budget categories, variance direction).

## Tokens

The theme file defines:

- Variables required by BlazorBlueprint (`--background`, `--primary`, `--chart-*`, sidebar variables, alert colours).
- Potsure product variables for the three fixed budget categories and for under/over (and foreground pairs for text on those colours).

Charts that compare allocation, funding, and activity should use the planned/actual token aliases documented in the theme file, not arbitrary palette slots.

Colour is never the only signal: pair semantic colour with labels, badges, or words such as "Under" and "Over".

## Components

| Component | Use when |
|-----------|----------|
| `PotsureMoney` | Displaying a `decimal` amount in UI (uses `UkCurrencyDisplay`) |
| `PotsureCategoryBadge` | Showing Needs, Wants, or Savings & debt |
| `PotsureUnderOver` | Showing variance with direction text and semantic styling |
| `PotsurePageHeader`, `PotsureSection`, `PotsureStatTile`, `PotsureRelatedNav`, `PotsureLoadingState`, `PotsureEmptyState` | Shared layout and feedback |

Use `BbButton`, `BbInput`, `BbDataTable`, `BbAlert`, and chart components directly on feature pages.

## Layout and styling

- Prefer BlazorBlueprint layout utilities with the `bb:` prefix in Razor `class` attributes.
- The app may compile a small Tailwind bundle in `wwwroot/css/` for unprefixed utilities used on shell markup; do not `@source` the BlazorBlueprint package from that build.
- Load order in `App.razor`: Potsure theme CSS, then `css/potsure-components.css`, then `blazorblueprint.css`, then `css/app.css`. Keep `theme-init.js` as a blocking script after stylesheets.

## Accessibility and themes

- Meet NFR-8: keyboard navigation, visible focus, sensible heading order (`PotsurePageHeader` / `BbSectionHeader`), and `aria-*` on charts and nav where the page already does so.
- Support light and dark via the `.dark` class ( `BbDarkModeToggle` ). Check contrast for product tokens in both modes.

## Future native clients

If iOS, Android, or desktop apps are added later, they should follow each platform's design conventions. Reuse `Potsure.Budgeting` and related libraries, not Blazor components or this CSS file. Replicate token *meanings* (category colours, under/over) in platform-native theme APIs.