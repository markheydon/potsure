# Contributing

Read [docs/product-specification.md](docs/product-specification.md), [GOALS.md](GOALS.md), [SCOPE.md](SCOPE.md), [ROADMAP.md](ROADMAP.md), [CONVENTIONS.md](CONVENTIONS.md), and [VERSIONING.md](VERSIONING.md). Further guides are listed in [docs/README.md](docs/README.md). Web UI work: [docs/design-system.md](docs/design-system.md) and [adr/adr-0001-web-design-system.md](adr/adr-0001-web-design-system.md).

## Development

The recommended environment is the [Dev Container](docs/dev-container.md) (Aspire, Docker, Spec Kit, and HTTPS dev certificates configured on create).

```bash
dotnet format Potsure.slnx --verify-no-changes
dotnet build Potsure.slnx -c Release -warnaserror
dotnet test Potsure.slnx -c Release --no-build
```

Automated coverage is layered under `tests/Potsure.*.Tests`: golden parsing, budgeting maths, infrastructure orchestration, hosted Identity HTTP via `WebApplicationFactory`, Playwright UI smoke (`Category=Playwright` in `Potsure.Web.Tests`), and Aspire plus Azurite `userdata` integration (`Category=AspireE2E` in `Potsure.AppHost.Tests`). CI runs unit and integration tests in the **Build & Test** job; browser journeys run separately in **Playwright E2E** (Chromium install, Aspire, and longer timeouts). Locally set `POTSURE_SKIP_PLAYWRIGHT=1` or `POTSURE_SKIP_ASPIRE_E2E=1` when browsers or Docker are unavailable. Manual checks follow the acceptance outcomes in [docs/product-specification.md](docs/product-specification.md) and the active slice quickstart under `specs/` when one exists (for example [specs/001-monzo-csv-ingest/quickstart.md](specs/001-monzo-csv-ingest/quickstart.md)). See [CONVENTIONS.md](CONVENTIONS.md) (Testing).

For defect triage outside a feature slice, use the Spec Kit bug extension (`.specify/extensions/bug/`, skills `speckit-bug-*`). Reports live under `.specify/bugs/<slug>/`.

## Pull requests

Follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md) and [plan/LABEL_STRATEGY.md](plan/LABEL_STRATEGY.md).

By participating, you agree to [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
