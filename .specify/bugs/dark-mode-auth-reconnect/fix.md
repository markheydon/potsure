# Bug Fix: Dark mode on reconnect dialog and auth pages

- **Slug**: dark-mode-auth-reconnect
- **Fixed**: 2026-12-31T17:00:00Z
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Added BlazorBlueprint’s static reconnection dialog markup to the host page so paused and reconnecting circuits use theme tokens instead of the framework’s white overlay. Added an interactive `ThemeInitializer` at the app root so `ThemeService` (and `theme.js`’s mutation guard) runs early on every circuit, including static account pages after enhanced navigation.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/Potsure.Web/App.razor` | modified | Reconnect modal block; `ThemeInitializer` |
| `src/Potsure.Web/Components/ThemeInitializer.razor` | added | Calls `ThemeService.InitializeAsync` on first interactive render |
| `tests/Potsure.Web.Tests/HostReconnectMarkupTests.cs` | added | Pins host reconnect markup structure |

## Diff Highlights (optional)

Host page now includes `#components-reconnect-modal` with `bb-reconnect-dialog`, `data-when` state spans, and framework hook ids (`components-reconnect-current-attempt`, etc.), matching BlazorBlueprint 4.3 `CodeExamples/Guides/Reconnection/markup.txt`.

`ThemeInitializer` is a zero-UI interactive component that initialises theme JS state as soon as the Blazor Server circuit connects, before users rely only on `theme-init.js` (which does not register the `desired` guard state).

## Tests Added or Updated

- `HostReconnectMarkupTests.AppRazor_IncludesBlazorBlueprintReconnectDialogMarkup` — ensures `App.razor` ships the custom reconnect element and key child structure.

## Local Verification

- Commands run: `dotnet build src/Potsure.Web/Potsure.Web.csproj -c Release -warnaserror` → succeeded
- Commands run: `dotnet test tests/Potsure.Web.Tests/Potsure.Web.Tests.csproj -c Release --filter FullyQualifiedName~HostReconnectMarkup` → passed
- Commands run: `dotnet test tests/Potsure.Web.Tests/Potsure.Web.Tests.csproj -c Release` → passed
- Manual checks: not run (reconnect overlay and login → register dark mode should be verified in the browser)

## Deviations from Assessment

- Did not change `Program.cs` `ThemeOptions`; defaults already match `theme-init.js` behaviour.
- Did not update `docs/design-system.md` (listed as optional).
- `AuthLayout.razor` unchanged; toggle already matches `MainLayout` variant (`Ghost`) with required `InteractiveServer` on static account pages.

## Follow-ups

- Manually verify dark mode: pause circuit → reconnect dialog readable; navigate `/Account/Login` → `/Account/Register` with dark preference persisted.
- Confirm whether register stays light on cold load to `/Account/Register` only (open question in assessment).