<!--
Sync Impact Report
- Version change: (none) → 1.0.0
- Modified principles: Initial adoption (no prior constitution file)
- Added sections: Core Principles I–VI; Product & Budget Model Constraints;
  Development Workflow & Quality Gates; Governance
- Removed sections: n/a
- Deferred TODOs: none
-->

# Potsure Constitution

## Core Principles

### I. Code Quality

All production code MUST follow a single, consistent C# style: small focused units, no dead
code, and warnings treated as errors. Public APIs MUST use dependency injection; I/O MUST use
async/await with `CancellationToken` propagated on public async methods; nullable reference
types MUST be enabled and honoured; immutable data shapes SHOULD prefer `record` types where
appropriate; outbound HTTP MUST use `IHttpClientFactory` and typed clients. Analyzers and
`dotnet format --verify-no-changes` MUST pass in continuous integration before merge.

**Rationale:** Consistent mechanical standards reduce review friction and catch defects early,
so contributors and agents can change code safely without reinventing patterns per file.

### II. Testing Discipline

Every behaviour change that affects production code MUST land with tests appropriate to the
area. The budgeting core MUST have unit tests whose expected results are stated explicitly
and verified independently of the implementation (not snapshot-of-implementation alone).
Statement parsing MUST have golden-file tests. A small set of key user journeys MUST have
Playwright (C#) end-to-end tests. Tests MUST use xUnit v3 with Microsoft.Testing.Platform,
NSubstitute when mocks are required, and built-in `Assert` only. Aspire AppHost resource
modelling MUST NOT be unit-tested.

**Rationale:** Financial logic and import pipelines are high-impact; layered tests prove
correctness where regressions cost users trust and money.

### III. Maintainability

Domain logic MUST respect clear module boundaries: parsing and validation (`Potsure.Statements`),
recurrence detection (`Potsure.Recurrence`), pure budgeting (`Potsure.Budgeting`), and
reporting assembly (`Potsure.Reporting`). The budgeting core MUST remain pure and free of
host, database, and file I/O. Cross-cutting orchestration belongs in `Potsure.Infrastructure`;
the web host in `Potsure.Web`. New seams MUST be small, documented interfaces rather than
concrete type leakage across assemblies.

**Rationale:** Bounded contexts keep the budget kernel testable and let contributors change
import or UI workflows without entangling domain rules.

### IV. Security & Privacy by Default

The application handles highly sensitive personal financial data; security outranks convenience
in every decision. Every user input—including each uploaded statement and every form field—MUST
be validated and treated as untrusted; inputs MUST be sanitised before persistence or processing.
Financial data MUST be encrypted at rest and in transit. Every network-exposed hosted instance
(single-user or multi-tenant) MUST require authentication with passkey support. V1 MUST preserve
an account-free, local-only mode that is never bound to or exposed over a network. Raw statement
content, full account numbers, and equivalent secrets MUST NOT appear in logs. The system MUST
store the minimum data required for function and MUST support complete deletion of user data.

**Rationale:** Public hosting and self-hosting both assume breach-minded design; privacy failures
are not recoverable with patches alone.

### V. Documentation as a Deliverable

Work is not complete until documentation is. Public APIs, public types, and non-obvious logic
MUST carry XML documentation (or equivalent for non-C# artifacts). Architecture, contributor
workflow, and secure self-host setup MUST be maintained under `docs/` and linked from the
README where appropriate. Significant architectural choices MUST be recorded in `adr/`. UK
English MUST be used in documentation and comments; the em dash (U+2014) MUST NOT be used in
product-scope prose (see `CONVENTIONS.md`).

**Rationale:** OSS sustainability and safe self-hosting depend on docs being as rigorous as code,
not deferred until after merge.

### VI. Transparency & Openness

The project MUST remain a public open-source repository with readable history. Architectural
and product decisions MUST be traceable (ADRs, specs, constitution amendments). Contributions
MUST uphold this constitution; reviewers MUST block merges that violate non-negotiable mandates.

**Rationale:** Financial tooling requires inspectability and community trust; opaque process
undermines both.

## Product & Budget Model Constraints

These rules are product law for v1 and MUST NOT be weakened by implementation shortcuts.

### Budget categories and presets

- Exactly **three** fixed budget categories: **Needs**, **Wants**, and **Savings & Debt**.
- Exactly **two** selectable allocation presets: **50/30/20** (default) and **75/15/10**
  (alternative). Custom ratios or additional categories are out of scope for v1.
- **Bank pots** are optional, have **no hierarchy**, and each pot used in the budget maps to
  **exactly one** category. Mapped-pot amounts MUST be combined with direct category amounts
  **without double-counting**. Pots MUST NOT introduce custom budget ratios.

### Banking and import scope (v1)

- V1 supports **one Monzo bank account per user**.
- Imports MUST accept **only Monzo-format CSV statement files**.
- Multi-account consolidation and multi-provider imports are **outside v1 scope**.

### Deployment governance

- Secure **self-hosting** MUST remain a supported deployment path with documented setup.
- **Account-free local-only** use MUST remain available in v1 for users who do not want accounts
  or network exposure; this mode MUST NOT be weakened to ease hosted-only features.

## Development Workflow & Quality Gates

Compliance with this constitution is enforced at pull request time. Before merge, contributors
MUST satisfy the checks in `AGENTS.md` and `plan/PULL_REQUEST_POLICY.md`, including:

- `scripts/verify-no-em-dash.sh`
- `dotnet format Potsure.slnx --verify-no-changes`
- `dotnet build Potsure.slnx -c Release -warnaserror`
- `dotnet test Potsure.slnx -c Release` (full test run after dependency changes)

Runtime development guidance lives in `CONVENTIONS.md`, `GOALS.md`, `SCOPE.md`, and
`docs/product-specification.md`. Where the constitution and product specification disagree on
non-negotiable mandates, the constitution wins until formally amended.

Spec Kit phases (`/speckit-specify`, `/speckit-plan`, `/speckit-tasks`, `/speckit-implement`)
MUST treat this document as binding input; feature specs MUST NOT contradict Principles I–VI or
Product & Budget Model Constraints without a constitution amendment.

When modelling dependencies in .NET Aspire AppHost, integrated resources (SQL, caches, messaging,
and similar) MUST be consumed through the Aspire integration packages and dependency injection;
MUST NOT use guessed or hard-coded connection strings when AppHost already models the resource.

Central package management: new package versions are declared only in `Directory.Packages.props`;
package additions or removals require explicit owner approval per `AGENTS.md`.

## Governance

- This constitution supersedes informal practice for agent and human contributors when conflicts
  arise.
- **Amendments** require an explicit change to `.specify/memory/constitution.md`, a version bump
  per semantic versioning below, and human review before merge. Material product mandate changes
  SHOULD be reflected in `docs/product-specification.md` in the same programme of work.
- **Versioning policy:** MAJOR for backward-incompatible removal or redefinition of principles or
  non-negotiable mandates; MINOR for new principles or materially expanded guidance; PATCH for
  clarifications and non-semantic wording.
- **Compliance review:** Pull request reviewers MUST verify constitution adherence for behaviour,
  security, testing, and documentation. Exceptions require a documented amendment, not silent drift.

**Version**: 1.0.0 | **Ratified**: 2026-12-29 | **Last Amended**: 2026-12-29