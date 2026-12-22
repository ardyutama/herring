# Herring

*Sharply sorted. Swiftly shortlisted.*

Herring organizes emailed (`.eml`) and Google Forms CSV job applications into Vacancies and Intake Rounds so HR can review candidates in one workspace.

In the review workspace, you read attached PDF CVs inline, record Manual Requirement Reviews, and decide on candidates with keyboard shortcuts or buttons. Herring evaluates Screening Rules against Form Responses and tracks Hire Outcomes against each vacancy's Needed Hires. It generates Prepared Messages from vacancy Email Templates for HR to copy or open in an email client.

Herring is the product brand. `hr-sat.*` remains the internal solution and project prefix across the repository.

## Prerequisites

- [mise](https://mise.jdx.dev/) (manages .NET 11, Node 24, and dev tasks)
- Docker (PostgreSQL 18 via `compose.yml` and Testcontainers for backend integration tests)
- .NET 11 SDK (pinned by `global.json`)

## Run locally

Start PostgreSQL 18, the ASP.NET Core Web API (`http://localhost:5086`), and the Vue 3 Vite client (`http://localhost:5173`):

```sh
mise run dev
```

`mise run setup` runs automatically before starting PostgreSQL. It generates a local password in `secrets/db_password.txt` (gitignored) and syncs `ConnectionStrings:Database` into `dotnet user-secrets` for `src/hr-sat.Web.Api`.

Stop PostgreSQL without removing data:

```sh
mise run db:stop
```

## Verify

Run backend tests (requires Docker for Testcontainers PostgreSQL 18):

```sh
dotnet test tests/hr-sat.Tests/hr-sat.Tests.csproj
```

Run client lint, type-check, tests, and production build:

```sh
cd src/hr-sat.Client
npm run lint
npm run type-check
npm run test
npm run build
```

## Documentation

- `AGENTS.md` contains architecture rules, verification commands, and the rule enforcement table.
- `CONTEXT.md` defines the domain glossary.
- `docs/adr/` records accepted and amended architecture decisions.
- `docs/agents/` holds stack-specific guides (`dotnet.md`, `vue.md`, `workflow.md`, `testing.md`, `issue-tracker.md`, `domain.md`).
- `docs/brand/` holds the Herring brand guide, design tokens, icons, and lockups.
- `docs/discovery/` holds product discovery sketches, user stories, and early schema notes.
- `.scratch/` holds active unshipped feature specs and tickets (currently `.scratch/v3/`).
