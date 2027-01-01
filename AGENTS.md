# Agent Instructions

Repository-specific operating rules for AI coding agents.

## Core Context

Read before non-trivial changes:

- `docs/README.md` - index of operator and contributor guides under `docs/`
- `docs/product-specification.md` - captured v1 product specification
- `GOALS.md`
- `SCOPE.md`
- `ROADMAP.md` - programme epics and slice order
- `CONVENTIONS.md`
- `.specify/memory/constitution.md` - non-negotiable engineering mandates (v1.0.0; amend via `/speckit-constitution` when gates change)
- Active feature under `specs/` (see `.specify/feature.json` when a numbered slice is in progress)
- `adr/` - accepted decisions, once recorded

`plan/FEEDBACK.md` holds manual testing notes and ideas only. It is **not** product direction, a backlog, or a substitute for the active feature spec. Do not implement or steer Spec Kit from it unless the user explicitly promotes an item into `specs/`.

## Language

UK English in documentation, comments, and user-facing text. Do not use the em dash (U+2014); see `CONVENTIONS.md` (Documentation).

## Tech Stack

- .NET 10.0 (SDK pinned in `global.json`).
- xUnit v3 with Microsoft.Testing.Platform; NSubstitute when mocks are required; built-in asserts only.

## Aspire & dependencies

Follow the constitution for engineering gates; follow [docs/product-specification.md](docs/product-specification.md) for product intent and [CONVENTIONS.md](CONVENTIONS.md) for coding rules. Operational expectations:

### Aspire AppHost resources

When the distributed app is modelled in a .NET Aspire AppHost, consume every integrated
resource (SQL Server, caches, messaging, and similar) through the dependency-injection
registrations and client types supplied by the matching Aspire integration package. Do **not**
construct connections from guessed, assumed, or hard-coded connection strings when AppHost
already models that resource. Wire AppHost project references and register clients as each
integration documents - for example,
[Add the SQL Server client](https://aspire.dev/integrations/databases/sql-server/sql-server-connect/#add-the-sql-server-client).

Use the **Aspire agent skills plugin** (`aspire-skills/aspire` in [`.cursor/settings.json`](.cursor/settings.json))
for `aspire`, `aspireify`, orchestration, monitoring, and deployment workflows when wiring or
changing AppHost resources. Potsure-specific skills remain under `.agents/skills/`; do not
restore copied `.agents/skills/aspire*` trees on Aspire 17+ (they override the plugin).
The OpenCode Aspire skills arrive through the HTTP catalog in `opencode.jsonc` rather than the
shared skill tree.

### Central package management

Do not add or remove NuGet packages unless the user has explicitly instructed that work (see
**Not Allowed Without Explicit Instruction** below). When implementation **does** introduce
packages, or when you are explicitly maintaining central versions:

- Add package versions only in `Directory.Packages.props` (central package management).
- Pin each newly introduced package at the **latest stable version available at the time it
  is added**.
- Before finishing dependency-related work, run:

```bash
dotnet package list --outdated
```

Upgrade centrally managed packages to the latest compatible versions where appropriate, then
run the full test suite (not only `--no-build`) after any version changes:

```bash
dotnet test Potsure.slnx -c Release
```

## Spec Kit

Workflow commands: `.cursor/commands/` (e.g. `do-implement.md`). Skills: `.cursor/skills/speckit-*`. Do not edit `.specify/` or Spec Kit skill sources unless the user explicitly asks.

Typical feature flow: pick the next slice from [ROADMAP.md](ROADMAP.md) → `/speckit-specify` → `/speckit-plan` → `/speckit-tasks` → implement (optional analyze/converge steps). Amend the constitution with `/speckit-constitution` when non-negotiable mandates change.

Bug triage (optional): installed extension under `.specify/extensions/bug/` drives assess → fix → test via `.cursor/skills/speckit-bug-*`, writing reports under `.specify/bugs/<slug>/`.

## Skills

Project skills live in `.agents/skills/`. Both Cursor and OpenCode discover this directory, so a
skill placed here works in both tools.

| Skill | Use when |
|---|---|
| `create-architectural-decision-record` | Creating or major-updating an ADR |
| `documentation-writer` | Diátaxis-aligned documentation |
| `project-documentation` | Project-aware docs placement |
| `code-review` | PR or branch review before merge (see `.cursor/commands/loop-code-review.md`) |
| `principal-engineering` | Non-trivial implementation, refactors, analyzer/build fixes, EF migrations, new abstractions - keep changes architecturally sound and root-cause based |
| `blazor-blueprint` | BlazorBlueprint official llms docs (`Bb*` APIs). In this repo, host is `src/Potsure.Web/`. |
| `dotnet-inspect` | Evidence for .NET packages, platform libraries, assemblies, APIs, and API version diffs |
| Aspire skills plugin (`aspire`, `aspireify`, `aspire-orchestration`, and related) | AppHost exists or you are wiring/deploying Aspire resources |
| Microsoft Learn MCP (`microsoft-docs`, `microsoft-code-reference`) | Official Microsoft/Azure docs and code samples; the `microsoft-learn` MCP server is registered in `opencode.jsonc` |

### Vendored upstream skills

`.agents/skills/` also holds skills vendored from two upstream projects:

| Upstream | Vendored skills | Purpose |
|---|---|---|
| [dotnet/skills](https://github.com/dotnet/skills) | 37 | .NET, Blazor, EF Core, MSBuild, testing, and diagnostics guidance for this repository's stack |
| [MicrosoftDocs/mcp](https://github.com/MicrosoftDocs/mcp) | 3 | Driving the Microsoft Learn MCP server for official documentation |

Rules for the vendored tree:

- **Managed by `scripts/sync-agent-skills.sh`.** Do not hand-edit vendored skill files; local edits are
  lost on the next sync. Change upstream selection in the script instead.
- **Curated subset only.** The script selects a narrower set than upstream publishes, matched to this
  repository's stack (.NET 10, Blazor, EF Core, xUnit v3 with Microsoft.Testing.Platform). MAUI,
  WinForms, .NET 11, AOT/PInvoke, template-engine, and MSTest/NUnit migration skills are deliberately
  excluded.
- **Upstream refs are recorded** in `.agents/skills/.upstream-dotnet-ref` and
  `.agents/skills/.upstream-docs-ref` so a sync is reproducible. Run the script with `--update` to
  move to the latest upstream `main`.
- **Do not restore copied `.agents/skills/aspire*` trees** on Aspire 17+ (they override the plugin).
  This refers to the Aspire plugin's own skills (`aspire`, `aspireify`, `aspire-orchestration`, and
  similar), not to unrelated upstream skills such as the vendored `add-aspire-to-blazor`. The same
  applies to any skill that would shadow one already provided by a plugin or the Aspire skills
  catalog in `opencode.jsonc`.
- **Third-party content is exempt from the em dash rule** in `CONVENTIONS.md`. Vendored skill text is
  kept byte-for-byte identical to upstream so that syncs stay clean and diffs remain reviewable.
  Potsure-authored skill content under `.agents/skills/` remains in scope.

### OpenCode configuration

`opencode.jsonc` is the OpenCode server and project configuration. Notes for this repository:

- **MCP servers sit directly under `mcp`, not under `mcp.servers`.** The published schema at
  <https://opencode.ai/config.json> shows `mcp.servers`, but OpenCode 2.7.0 only honours the flat
  form here; nesting under `mcp.servers` results in "No MCP servers configured". Keep the flat
  shape and verify with `opencode mcp list` after any change.
- The `microsoft-learn` server is the Microsoft Learn documentation MCP endpoint. It needs no
  authentication and exposes `microsoft_docs_search`, `microsoft_docs_fetch`, and
  `microsoft_code_sample_search`.
- The `skills` block uses the object form with `urls`. It is marked deprecated in the schema but is
  the form that resolves the Aspire skills HTTP catalog.

## Task Routing

- **Code** (`src/`, `tests/`): `CONVENTIONS.md`.
- **Documentation** (`**/*.md` except `adr/`): documentation skills.
- **ADRs** (`adr/*.md`): ADR skill only.
- **Feature specs** (`specs/**`): Spec Kit skills and constitution compliance.

## Not Allowed Without Explicit Instruction

- Add or remove NuGet packages (except updating central versions in `Directory.Packages.props`
  when the user explicitly asks you to maintain dependencies - then follow **Central package
  management** above).
- Modify CI/CD behaviour.
- Commit secrets or API keys.

## Pull Request Workflow

Follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md) and [`.github/PULL_REQUEST_TEMPLATE.md`](.github/PULL_REQUEST_TEMPLATE.md).

Before opening a PR:

```bash
bash scripts/verify-no-em-dash.sh
dotnet format Potsure.slnx --verify-no-changes
dotnet build Potsure.slnx -c Release -warnaserror
dotnet test Potsure.slnx -c Release --no-build
```

Title shape: `[Type] Imperative summary (#NNN)` with labels from [plan/LABEL_STRATEGY.md](plan/LABEL_STRATEGY.md).

All agent-authored pull requests require human review before merge.
