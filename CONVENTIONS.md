> Coding and design conventions for this repository.

# Conventions

**Project:** Potsure  
**Last updated:** 2026-12-31

When in doubt, follow this file. Significant architecture changes need an ADR.

---

## Project Structure

Source layout follows **[ADR-0002: Feature-folder source layout](adr/adr-0002-feature-folder-source-layout.md)** (incremental adoption across projects).

```
src/
├── Potsure.AppHost/          # .NET Aspire distributed application host
├── Potsure.ServiceDefaults/  # Shared Aspire service defaults (telemetry, health)
├── Potsure.Budgeting/        # Pure budget kernel (money, presets, shared domain enums)
├── Potsure.Statements/       # Monzo CSV parse, validate, classify, dedupe
├── Potsure.Recurrence/       # Recurring pattern detection (I/O-free)
├── Potsure.Reporting/        # Period summaries and report DTO assembly (uses Budgeting)
├── Potsure.Data/             # EF Core DbContexts, entities, migrations (Identity and related)
├── Potsure.Infrastructure/   # DI, feature orchestration, persistence helpers - see profile below
├── Potsure.Web/              # Blazor host - see profile below
└── …
tests/
├── Potsure.Budgeting.Tests/
├── Potsure.Infrastructure.Tests/
├── Potsure.Recurrence.Tests/
├── Potsure.Reporting.Tests/
├── Potsure.Statements.Tests/
├── Potsure.Web.Tests/        # WebApplicationFactory; Playwright UI smoke (file-backed document stores)
├── Potsure.AppHost.Tests/    # Aspire.Hosting.Testing, Azurite userdata, AspireE2E Playwright
└── …
samples/
└── monzo/                    # Placeholder for golden CSV fixtures (see README there)
```

### Domain logic assemblies

The four `Potsure.{Budgeting,Statements,Recurrence,Reporting}` projects are **bounded contexts**: each assembly is the feature boundary (internal `Features/` subfolders only if a context grows large). They stay free of EF and host I/O.

### `Potsure.Infrastructure` (application library profile)

Orchestration aligned with Web feature names:

- **`Features/Import/`**  -  statement upload pipeline (wraps `Potsure.Statements`).
- **`Features/Plan/`**  -  budget period, presets, pots, funding, plan queries.
- **`Features/Recurrence/`**  -  income/expense patterns, review, recurring summary read model.
- **`Features/Reports/`**  -  report services, attribution, one-off categorisation, report queries (wraps `Potsure.Reporting` builders).
- **`Features/Export/`**  -  export snapshot and file formats.

Cross-cutting (not under `Features/`): **`Persistence/`**, **`Tenancy/`**, **`Deletion/`**, root **`DependencyInjection.cs`**.

Namespaces: `Potsure.Infrastructure.Features.{FeatureName}` for feature code.

### `Potsure.Web` (Blazor profile)

Product capability folders (orchestration lives in Infrastructure under the same names where 1:1):

- **`Features/Import/`**  -  statement import wizard UI.
- **`Features/Plan/`**  -  budget period, presets, pots, funding settings.
- **`Features/Recurrence/`**  -  pattern review and recurring summary UI.
- **`Features/Reports/`**  -  reports, attribution, one-off categorisation UI.
- **`Features/Privacy/`**  -  export and permanent deletion UI (`/privacy`). Maps to Infrastructure **`Features/Export/`** and **`Deletion/`** (not a separate Infrastructure `Privacy/` folder).

- **`Features/{Name}/Pages/`**  -  routable product UI (`@page`).
- **`Features/{Name}/Components/`**  -  non-route UI used only within that feature.
- **`Components/`**  -  app shell only: `App.razor`, `Routes.razor`, `Layout/`, `Shared/`, shell `Pages/` (home, error), Identity **`Account/`** (template-shaped).
- **`Configuration/`**, **`Services/`**, **`Security/`**, **`Tenancy/`**, **`Telemetry/`**, **`Resources/`**  -  cross-cutting web host code (not feature domains). Privacy-specific adapters (e.g. export reauthentication bridge) may live under **`Features/Privacy/`** when they change with that UI.

Namespaces for feature code: `Potsure.Web.Features.{Name}.Pages`, `.Components`, or feature root (e.g. `Potsure.Web.Features.Privacy` for co-located helpers).

Project-wide Razor `@using` directives: **`_Imports.razor`** at the Web project root (shell `Components/_Imports.razor` is a pointer only).

Aspire AppHost and ServiceDefaults sit alongside domain and host projects; run the app through AppHost in development when using integrated blob storage. Update this section when layout changes.

---

## C# patterns

- **Async/await** for I/O; propagate `CancellationToken` on public async APIs.
- **Nullable reference types** enabled (`Directory.Build.props`).
- **Treat warnings as errors** in all projects.
- **XML documentation** on public API members.
- **HTTP outbound calls** (if any): use `IHttpClientFactory` and typed clients; record significant HTTP client choices in an ADR.

### Web UI (Potsure.Web)

Governance: **[ADR-0001: Web design system and UI kit](adr/adr-0001-web-design-system.md)**. Explanation: [docs/design-system.md](docs/design-system.md).

- **Kit**: compose **BlazorBlueprint** (`Bb*`) for generic controls (buttons, inputs, tables, alerts, dialogs, charts). Do not replace the kit with ad hoc HTML controls.
- **Identity**: brand and product colours live in **`wwwroot/styles/themes/potsure.css`**. Do not treat stock BlazorBlueprint demo themes as the product look.
- **Product wrappers** (`Components/Shared/Potsure*.razor`): use for Potsure-specific presentation only:
  - `PotsureMoney` for sterling amounts (backed by `UkCurrencyDisplay`).
  - `PotsureCategoryBadge` for Needs / Wants / Savings & debt.
  - `PotsureUnderOver` for under/over amounts (text label plus semantic colour; never colour alone).
  - `PotsurePageHeader`, `PotsureSection`, `PotsureStatTile`, `PotsureRelatedNav`, `PotsureLoadingState`, `PotsureEmptyState` for shared chrome and empty/loading states.
- **Money in Razor**: prefer `PotsureMoney` or `UkCurrencyDisplay.Format` / `FormatAbs`. Avoid manual `£` plus `ToString("F2")`.
- **Categories**: prefer `PotsureCategoryBadge` or `BudgetCategoryDisplay.Format`; keep labels aligned with `BudgetCategoryDisplay` (UK English, "Savings and debt").
- **Layout classes**: prefer `bb:`-prefixed utilities on feature and shell markup. App Tailwind output in `wwwroot/css/app.css` is for unprefixed shell utilities only; never `@source` the BlazorBlueprint package from `app-input.css`.
- **Accessibility**: preserve keyboard order, focus rings, heading levels, and chart/table `aria-*` on new UI. Check light and dark contrast when changing tokens.
- **Icons**: Lucide via `BlazorBlueprint.Icons.Lucide` (`LucideIcon`), consistent with existing pages.

---

## Testing

Align with [.specify/memory/constitution.md](.specify/memory/constitution.md) (testing discipline, Playwright for key UI journeys). Keep golden parsing tests and independently verified budgeting results as described in [docs/product-specification.md](docs/product-specification.md).

- **xUnit v3** with Microsoft.Testing.Platform.
- **NSubstitute** when mocks are required.
- **Built-in `Assert` only**  -  no FluentAssertions, Shouldly, Moq, NUnit, or MSTest.
- **Golden-file tests** for Monzo statement parsing; **independently verified expected results** for the budgeting core (not snapshot-of-implementation checks alone).
- **Area-appropriate tests** in matching `tests/Potsure.*.Tests` projects; hosted Identity HTTP smoke via `WebApplicationFactory` in `Potsure.Web.Tests` (file document stores substitute blob for speed).
- **Aspire integration** in `tests/Potsure.AppHost.Tests` (`Aspire.Hosting.Testing`, Azurite `userdata`, `Category=AspireE2E` Playwright); orchestration harnesses stay file-backed in `Potsure.Infrastructure.Tests`.
- **Do not unit-test** Aspire AppHost resource modelling.
- Test classes: `[ClassName]Tests`. Test methods: `Method_State_Expected`.

---

## Documentation

- UK English in docs and comments.
- Do not use the em dash (Unicode U+2014) in user-facing text, code comments, or documentation in product scope (`src/`, `tests/`, `docs/`, `adr/`, `specs/`, and related root markdown). Use spaced ASCII hyphen ` - ` for prose breaks; use a single `-` for empty or missing UI values (for example table placeholders).
- User-facing docs in `docs/` when the README is not enough; see `.agents/skills/project-documentation/`.
