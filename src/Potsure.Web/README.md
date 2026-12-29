# Potsure.Web

Blazor Server host for Potsure. Pages and feature UI use the feature-folder layout under `Features/` ([ADR-0002](../../adr/adr-0002-feature-folder-source-layout.md)); see the table below. UI identity follows [ADR-0001](../../adr/adr-0001-web-design-system.md).

| You are adding… | Location |
|-----------------|----------|
| A product page (`@page`) | `Features/{FeatureName}/Pages/` |
| UI used only within one feature | `Features/{FeatureName}/Components/` |
| Shell layout, nav, home/error routes | `Components/Layout/`, `Components/Pages/` |
| Cross-feature chrome and product wrappers | `Components/Shared/` (`Potsure*` components) |
| Identity / Account | `Components/Account/` |
| Host config, reauth, OTel, security helpers | `Configuration/`, `Services/`, `Security/`, `Telemetry/`, `Tenancy/` |
| Privacy export/delete bridge types | `Features/Privacy/` (e.g. reauthentication adapter for export) |

Razor `@using` directives: project root **`_Imports.razor`**.

**Styling:** Potsure theme tokens in `wwwroot/styles/themes/potsure.css` (Sunset-derived brand plus product semantics). BlazorBlueprint stylesheet from NuGet. App Tailwind build: edit `wwwroot/css/app-input.css`, output `wwwroot/css/app.css` (see [docs/design-system.md](../../docs/design-system.md)). Global wiring: `App.razor`, `Program.cs`, `Components/Layout/`.