# Contributing

Read [docs/product-specification.md](docs/product-specification.md), [GOALS.md](GOALS.md), [SCOPE.md](SCOPE.md), [ROADMAP.md](ROADMAP.md), [CONVENTIONS.md](CONVENTIONS.md), and [VERSIONING.md](VERSIONING.md).

## Development

The recommended environment is the [Dev Container](docs/dev-container.md) (Aspire, Docker, Spec Kit, and HTTPS dev certificates configured on create).

```bash
dotnet format Potsure.slnx --verify-no-changes
dotnet build Potsure.slnx -c Release -warnaserror
dotnet test Potsure.slnx -c Release --no-build
```

Automated coverage is layered unit and integration tests under `tests/Potsure.*.Tests` (golden parsing, budgeting maths, infrastructure, hosted Identity HTTP). Manual checks follow the acceptance outcomes in [docs/product-specification.md](docs/product-specification.md) and the active slice quickstart once that slice exists. See [CONVENTIONS.md](CONVENTIONS.md) (Testing).

## Pull requests

Follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md) and [plan/LABEL_STRATEGY.md](plan/LABEL_STRATEGY.md).

By participating, you agree to [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
