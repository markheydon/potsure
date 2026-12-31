# Bug Assessment: Dark mode on reconnect dialog and auth pages

- **Slug**: dark-mode-auth-reconnect
- **Created**: 2026-12-31T16:50:00Z
- **Source**: pasted text
- **Verdict**: valid
- **Severity**: high

## Report (verbatim or summarized)

Two issues around dark mode:

1. **Reconnect / resume UI** – When the Blazor circuit is paused or reconnecting, the overlay does not honour the current dark mode setting. In dark mode the user sees a white background with no visible text (likely foreground text matching the background), with only a blue **Resume** button visible. This is unusable.

2. **Registration (and auth consistency)** – The registration page stays in light mode while the login page (first screen in dark mode) appears correctly dark. The reporter expects all sign-in / sign-up flows to behave like the main app: theme toggle in the top-right, ability to change mode, and the same default-when-no-selection logic as `MainLayout`.

The reporter notes uncertainty whether reconnect UI can read Blazor theme state without an active circuit; even if defaults must be static, the current fallback must remain readable.

## Symptom

**Issue A:** After a circuit pause or disconnect, the framework reconnect dialog renders as a near-blank white panel with illegible messaging in dark mode; only the primary action button is visible.

**Issue B:** Navigating within auth flows (e.g. login then register) leaves register on a light-themed surface while login matched dark mode; auth chrome should stay aligned with `bb-theme` / `BbDarkModeToggle` behaviour across all account pages.

## Reproduction

1. Enable dark mode (OS preference and/or `BbDarkModeToggle` so `localStorage` key `bb-theme` has `isDarkMode: true`, or rely on `prefers-color-scheme: dark` on first load).
2. Use the hosted Blazor Server app until the circuit pauses or drops (sleep laptop, stop AppHost briefly, or use dev tools to simulate disconnect).
3. Observe the reconnect / **Resume** overlay – expect themed dialog; actual white panel with hidden text in dark mode.

For issue B:

1. With dark mode active, open `/Account/Login` (full navigation or redirect from `/`).
2. Confirm login uses dark surfaces.
3. Follow **Sign up** to `/Account/Register` (client-side enhanced navigation via `BbLink`).
4. Observe register renders light while login was dark; toggle may disagree with page surfaces after navigation.

[NEEDS CLARIFICATION: whether issue B also appears on a cold full-page load directly to `/Account/Register` with dark preference already saved.]

## Suspected Code Paths

- `src/Potsure.Web/App.razor` – Host page loads theme scripts and styles but has no `#components-reconnect-modal` markup; only `#blazor-error-ui` for errors.
- `blazorblueprint.css` (NuGet `BlazorBlueprint.Components` 4.3.0) – Documents and styles `#components-reconnect-modal` using theme CSS variables; styles are unused without host markup.
- `src/Potsure.Web/Components/Layout/AuthLayout.razor` – Account shell with `BbDarkModeToggle` (`InteractiveServer`); shared by login/register via `_Imports.razor`.
- `src/Potsure.Web/Components/Account/Pages/_Imports.razor` – `@layout AuthLayout` and `[ExcludeFromInteractiveRouting]` on all account pages (static SSR identity UI).
- `theme-init.js` / `theme.js` (BlazorBlueprint static assets) – Apply `.dark` before first paint from `localStorage`; `theme.js` guards against enhanced navigation stripping `<html>` theme attributes when `ThemeService` is active.
- `src/Potsure.Web/Components/Account/Pages/Login.razor`, `Register.razor` – Same layout and card primitives; differences are unlikely in page markup.

## Root Cause Hypothesis

**Issue A (high confidence):** Blazor Server looks for a static `#components-reconnect-modal` element in the host page. Potsure does not define one. The runtime falls back to the framework’s built-in overlay and injected stylesheet (plain white box). BlazorBlueprint already ships theme-aware CSS for the custom modal, but it never applies. The custom dialog can still follow dark mode because it uses `--background`, `--foreground`, and related tokens on `<html>`, which `theme-init.js` sets without a live circuit; the problem is the wrong UI path, not inability to theme reconnect.

The white overlay plus default text colours in dark mode produces low-contrast or invisible copy while the primary button remains visible (matches reporter symptoms).

**Issue B (medium confidence):** Auth pages already use `AuthLayout` with a header toggle, so the gap is likely **theme persistence across enhanced navigations**, not missing layout. Identity pages are statically rendered (`ExcludeFromInteractiveRouting`). Login on first full load gets `.dark` from `theme-init.js`. Navigating login → register via Blazor enhanced page refresh can merge server-rendered `<html>` (no `.dark` class server-side) into the live document and strip client theme classes—documented behaviour in BlazorBlueprint `theme.js` (related to prior issue #400). Until `ThemeService` re-applies state, register appears light. `AuthLayout`’s toggle uses an interactive island while much of the page is static, which can exacerbate DOM versus service mismatch. Aligning defaults with the main app may also need explicit `ThemeOptions` if defaults differ from `ThemeService` + `theme-init` parity.

## Proposed Remediation

**Preferred:**

1. **Reconnect dialog** – Add the static `#components-reconnect-modal` HTML structure to `App.razor` (body, alongside `Routes`), matching BlazorBlueprint’s documented markup pattern (`bb-reconnect-dialog`, `data-when` state blocks, action buttons). No Blazor component is required; the framework toggles classes on the static element. Existing `blazorblueprint.css` rules then apply token-backed colours in light and dark. Verify paused-circuit and reconnect-failed copy is readable in both modes.

2. **Auth theme parity** – Treat account flows as part of the global theme story:
   - Align `BbDarkModeToggle` in `AuthLayout` with `MainLayout` (same variant/placement; consider whether `@rendermode="InteractiveServer"` is still required once wiring is consistent).
   - Ensure `ThemeService` initialises early on auth routes (toggle render + persisted `bb-theme`) so the `theme.js` mutation guard restores `.dark` after enhanced navigation between `/Account/Login`, `/Account/Register`, and related pages.
   - Optionally configure `AddBlazorBlueprintComponents` `ThemeOptions` (default dark, system preference detection, `PersistToLocalStorage`) explicitly so auth and app share one documented default.
   - Manually verify all anonymous account pages (forgot password, 2FA, confirmations, external login) after fixes.

**Alternatives:**

- Force full page loads (`data-enhance-nav="false"` or `forceLoad: true`) on auth links – restores `theme-init` on each page but worse UX and does not fix reconnect.
- Custom CSS only on framework-injected reconnect UI – fragile, not supported; host markup is the supported integration.

**Files likely to change**:

- `src/Potsure.Web/App.razor`
- `src/Potsure.Web/Components/Layout/AuthLayout.razor` (minor toggle/render alignment)
- `src/Potsure.Web/Program.cs` (optional `ThemeOptions`)
- `docs/design-system.md` (optional note on reconnect markup)

**Tests to add or update**:

- Manual test checklist: dark mode → pause circuit → resume dialog readable; login → register → forgot password with toggle and surfaces consistent.
- [Optional] Component or integration test asserting `App.razor` (or rendered host HTML) contains `#components-reconnect-modal` with expected child structure.

## Risks & Considerations

- Reconnect markup must stay in sync with the installed BlazorBlueprint version (`data-when` states, button hooks).
- Identity static pages must remain compatible with `ExcludeFromInteractiveRouting`; do not make account pages fully interactive solely for theme unless necessary.
- Regression on light mode and on “system default” when no `bb-theme` is stored (NFR-8 contrast).
- Hosted vs local-only deployment modes both use the same `App.razor` host.

## Open Questions

- [NEEDS CLARIFICATION: Does register stay light on a direct URL visit with saved dark preference, or only after in-app navigation from login?]
- [NEEDS CLARIFICATION: Should Potsure set `data-default-dark` on `theme-init.js` to match a product default, or keep OS `prefers-color-scheme` fallback?]