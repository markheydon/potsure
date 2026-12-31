# Potsure

Web application for running a **pots-based budget** from bank statements with minimal manual upkeep. Potsure discovers recurring income and payments from uploads, lets you confirm them instead of retyping, and shows **planned vs. actual** spending by category - the same check a spreadsheet gives, without weekly reconciliation drudgery.

Product direction and success criteria: [GOALS.md](GOALS.md). Boundaries: [SCOPE.md](SCOPE.md). Full product specification: [docs/product-specification.md](docs/product-specification.md). Delivery plan: [ROADMAP.md](ROADMAP.md).

## Quick start

```bash
dotnet build Potsure.slnx -c Release -warnaserror
dotnet test Potsure.slnx -c Release --no-build
```

## Repository layout

| Path | Purpose |
|------|---------|
| `src/` | .NET solution projects (domain libraries, `Potsure.Web`, Aspire AppHost); see [CONVENTIONS.md](CONVENTIONS.md) |
| `tests/` | xUnit test projects paired with `src/` assemblies |
| `GOALS.md`, `SCOPE.md`, `CONVENTIONS.md` | Product and coding context for humans and agents |
| `docs/` | Guides and reference ([index](docs/README.md): product spec, deployment, Dev Container, [design system](docs/design-system.md)) |
| `ROADMAP.md` | Programme roadmap for v1 epics |
| `AGENTS.md` | Cursor agent operating rules |
| `.specify/memory/constitution.md` | Project constitution (Spec Kit governance, v1.0.0) |
| `.specify/extensions/` | Optional Spec Kit workflow extensions (for example bug triage under `bug/`) |
| `specs/` | Epic roadmaps and later numbered feature specifications |
| `.cursor/rules/` | File-scoped agent constraints |
| `.agents/skills/` | Project skills (ADR, docs, code review, BlazorBlueprint, Aspire) |
| `.devcontainer/` | Dev Container definition (see [docs/dev-container.md](docs/dev-container.md)) |
| `plan/` | Release and PR policy |
| `adr/` | Architectural decision records |
| `samples/` | Non-secret fixtures (for example anonymised statement CSV placeholders) |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Security concerns: [SECURITY.md](SECURITY.md).

## Licence

MIT  -  see [LICENSE](LICENSE).
