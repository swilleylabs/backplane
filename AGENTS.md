# Backplane

Backplane is a self-hosted, extensible dashboard: a Blazor Server host, set up with YAML, that shows widgets
and full apps provided by **modules**. Each module is its own assembly. Backplane is generic: the
repository holds the host, the contracts and small **example modules** (Bookmarks, RSS and Market cycles).
Users write their own modules; the plan is to publish Backplane as NuGet packages for that (see
[architecture.md](docs/standards/architecture.md#distribution-planned)). Never add a module that is
specific to one person's setup.

Stack: .NET 11 / C# 15, Blazor Web App (Interactive Server), Aspire, OIDC sign-in (any provider;
Keycloak for local development), xUnit v3 + NSubstitute + Testcontainers. Deployed as containers
with Docker Compose on a VPS or homelab. Modules own their data: modules in this repository that
store data use MySQL 8 with [ElementSql](https://github.com/rswilley/ElementSql) and DbUp (via the optional `Backplane.Data.MySql` package), but
the host doesn't require a database and modules written elsewhere may use any store.

> **Status:** early. The host reads pages from a YAML file and renders widgets from modules; the
> example modules are Bookmarks, RSS and Market cycles. Keep the Layout and Commands sections current as the solution grows.

## Ground rules

- **Read the standards before you change code:** [docs/standards/](docs/standards/README.md).
  They are part of the task, and review checks them.
- **Modules reference only `Backplane.Abstractions`.** Never the Host, never another module.
- **Vertical slices.** A feature's page, use-case class, queries and helpers live together in
  `Features/<Area>/<Feature>/`. No repositories, dispatchers or "service" layers.
- **SQL lives in `IQuery<T>` classes and is always parameterized.** Writes use a unit of work
  that sets `WasSuccessful = true` last.
- **Expected outcomes are C# unions, not exceptions or `Result<T>`.** Callers use a switch
  expression over every case, with no `_` arm
  (see [csharp.md](docs/standards/csharp.md#unions-for-outcomes)).
- **Migrations are forward-only.** Never edit a merged migration. Add a new one. Each module
  owns `Migrations/V{n}__Description.sql`, embedded in its assembly and run by the host at startup.
- **Test against real MySQL** (Testcontainers), not mocks. Use NSubstitute only at seams you own.
- **Never commit secrets.** Use user-secrets locally and environment variables in production.

## Layout

```
src/Backplane.AppHost/            Aspire orchestration (AddDotnetProject, Aspire 17)
src/Backplane.ServiceDefaults/    Telemetry, health checks (/alive, /health in Development), resilience
src/Backplane.Abstractions/       Module and widget contracts (IDashboardModule, [Widget], DashboardWidget<T>)
src/Backplane.Data.MySql/         Optional package for modules that store data (AddMySqlModuleData, migration runner)
src/Backplane.Host/               Blazor Server app (AddBackplane / MapBackplane, YAML dashboard, pages)
src/Modules/Backplane.Modules.*/  One project per module
src/Modules/Backplane.Modules.Bookmarks/  Example module: a titled list of links (template for module authors)
src/Modules/Backplane.Modules.Rss/  Example module: latest items from RSS/Atom feeds (template for widgets that load data)
src/Modules/Backplane.Modules.MarketCycles/  Example module: daily economic cycle estimate and its history (template for modules with a page, data and a background job)
backplane.example.yml             Example dashboard file, used in Development
tests/Backplane.Host.Tests/       Host tests (WebApplicationFactory)
tests/Backplane.Modules.Rss.Tests/  RSS parser and loader tests (stub HttpMessageHandler, no network)
tests/Backplane.Modules.MarketCycles.Tests/  Daily run and history tests (MySQL; stubbed market data)
tests/Backplane.Data.MySql.Tests/  Migration runner tests (MySQL)
tests/Backplane.Testing/          Shared MySQL container fixture
tests/Backplane.Architecture.Tests/  Dependency rules and build-setting rules, read from the .csproj files
docs/standards/                   Coding standards
docs/factory.md                   The agent factory: shared in swilleylabs/.github; what is specific here
.github/workflows/                CI, and factory.yml, which calls the shared agent workflows
.github/actions/factory-setup/    .NET SDK and Aspire CLI setup, for CI and the agents
```

Package versions live only in `Directory.Packages.props`. Shared build settings live only in
`Directory.Build.props`, which also gives every `*.Tests` project xUnit v3 and NSubstitute.
Architecture tests fail if a project sets a version or overrides a shared setting.

## Commands

Prerequisites: the .NET 11 SDK (pinned in `global.json`), the Aspire CLI
(`dotnet tool install --global Aspire.Cli`, needed to build the AppHost) and Docker.

```bash
dotnet build Backplane.slnx                    # warnings are errors
dotnet format --verify-no-changes              # CI runs this; run `dotnet format` to fix
dotnet test                                    # needs Docker for integration tests
dotnet test -- --filter-not-trait "Category=Integration"   # unit tests only
dotnet run --project src/Backplane.AppHost     # full local stack
```

## Working an issue

The factory runs agents from GitHub labels; see [docs/factory.md](docs/factory.md).

1. Read the issue, especially its acceptance criteria and what's out of scope. If it's
   ambiguous, comment with your question instead of guessing.
2. Work on branch `agent/<issue>-<slug>` (the workflow creates it).
3. Make the smallest change that satisfies the issue. Match the patterns in nearby code.
4. Add tests for every acceptance criterion. For a bug, write the failing test first.
5. Before opening the PR, run `dotnet build`, `dotnet format --verify-no-changes` and
   `dotnet test`. All must pass.
6. Open the PR with a Conventional Commit title and a description in the format of
   [git-and-prs.md](docs/standards/git-and-prs.md), starting with `Closes #<issue>`.

**Done means:** the acceptance criteria are met, tests are added and passing, the build has no
warnings, and the PR description is complete.

## Don't

- Don't change `.github/`, `CODEOWNERS`, `Directory.Build.props`, `.editorconfig` or
  `docs/standards/` unless the issue asks for it.
- Don't suppress analyzer warnings without a scoped `#pragma` and a reason.
- Don't add a package without justifying it in the PR description.
- Don't refactor, rename or reformat code outside the issue's scope.
- Don't approve or merge pull requests.
