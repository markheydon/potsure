# Bug Verification: Dark mode on reconnect dialog and auth pages

- **Slug**: dark-mode-auth-reconnect
- **Tested**: 2026-12-31T17:06:00Z
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: partial

## Summary

Automated checks confirm the host ships BlazorBlueprint reconnect markup and targeted web tests pass. Aspire served the running `web` resource with `#components-reconnect-modal` in the initial HTML. Browser reproduction of dark-mode reconnect overlay readability and login → register enhanced navigation was not performed, so end-to-end confirmation of both reported issues remains open.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) | Manual: dark mode → pause circuit → inspect overlay | not-run | Requires interactive browser; structural fix verified via served HTML instead |
| Aspire served HTML (reconnect) | `aspire start` → `aspire wait web` → `curl http://localhost:5191/` | pass | Response includes `components-reconnect-modal` and `bb-reconnect-dialog` |
| New / updated tests | `dotnet test tests/Potsure.Web.Tests/Potsure.Web.Tests.csproj -c Release --filter FullyQualifiedName~HostReconnectMarkup` | pass | 1 test |
| Related web tests | `dotnet test ... --filter FullyQualifiedName~HostReconnectMarkup\|FullyQualifiedName~HostedIdentity` | pass | 6 tests |
| Regression suite | `dotnet test tests/Potsure.Web.Tests/Potsure.Web.Tests.csproj -c Release` | fail | Unrelated `ImportPlaywrightTests.Import_GoldenCsv_CompletesWithinThirtySeconds` timeout (120s) |
| Build | `dotnet build src/Potsure.Web/Potsure.Web.csproj -c Release -warnaserror` | pass | |
| Lint / type-check | `dotnet format Potsure.slnx --verify-no-changes --include src/Potsure.Web/ tests/Potsure.Web.Tests/` | pass | |

## Output Excerpts

Host reconnect test:

```
Test run summary: Passed!
  total: 1
  failed: 0
  succeeded: 1
```

Aspire `web` resource (after `aspire wait web`):

```
✅ Resource 'web' is healthy.
"urls": [{ "name": "http", "url": "http://localhost:5191" }]
```

Served root HTML (excerpt):

```
<div id="components-reconnect-modal"><div class="bb-reconnect-dialog" role="alertdialog" ...
```

Full-suite failure (unrelated to this fix):

```
failed ImportPlaywrightTests.Import_GoldenCsv_CompletesWithinThirtySeconds
Locator.WaitForAsync: Timeout 120000ms exceeded ... "Confirm mapping and import"
```

## Residual Risks

- Dark-mode contrast on the reconnect overlay when the modal is visible (`components-reconnect-show` / paused circuit) was not exercised in a browser.
- Auth issue B (register staying light after enhanced navigation from login) depends on `ThemeInitializer` + `ThemeService`; no Playwright or manual navigation check was run.
- Cold load of `/Account/Register` with saved dark preference (open question in assessment) remains unverified.
- `ImportPlaywrightTests` flakiness may mask unrelated regressions in CI until addressed separately.

## Recommendation

Treat the reconnect markup and test coverage as validated; schedule a short manual pass (dark mode, pause circuit, login → register via **Sign up**) on the Aspire-hosted app before closing the bug. If manual checks pass, upgrade this report to **verified**. If auth theme still drifts after navigation, reopen assessment with browser evidence. Re-run full `Potsure.Web.Tests` after investigating the import Playwright timeout if CI must be green.