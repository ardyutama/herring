# AGENTS.md

## Commit rules

Do not commit changes automatically. The maintainer commits and pushes manually.

## Product and code naming

`Herring` is both the user-facing product brand (UI copy, icons, public documentation, API reference titles, and desktop installers and data paths) and the internal solution, project, and namespace prefix (`Herring.slnx`, `src/Herring.*`, `tests/Herring.Tests`, `Herring.*`). Product project names use the `Herring.{Module}` form, npm package names use lowercase (`herring.client`), and Docker/skill identifiers use lowercase kebab-case (`herring-dev`, `verify-herring`).

## Architecture contract

Applies to every change on both tiers. One request is one backend slice, and one user flow is one frontend slice. Folders are feature-first. Shared code is earned and moves to `Shared/` or `src/shared/` only at its second same-reason consumer. Complete each feature as a vertical slice in `docs/agents/workflow.md` order: backend slice, frontend feature folder, then seam tests.

- **Backend (`src/Herring.{Domain,Application,Infrastructure,Web.Api}`):** Clean Architecture layers with vertical-slice use cases under `Features/{Feature}/{UseCase}/` and endpoints under `Endpoints/{Feature}/{UseCase}/`. Full conventions live in `.agents/skills/vertical-slice-dotnet/` (ADR-0005) and `docs/agents/dotnet.md`.
- **Frontend (`src/Herring.Client/`):** Thin route views under `src/pages/<page>/` compose flow modules under `src/features/<feature>/`. Features never import from `src/pages/` or a sibling feature's nested internals. Full conventions live in `.agents/skills/vue-feature-slices/` (ADR-0011) and `docs/agents/vue.md`.

## Verification commands

- Local full stack (PostgreSQL 18, Web API, Vite client): `mise run dev`
- Dependency vulnerability audit (NuGet and npm): `mise run audit`
- Backend tests (xUnit, NetArchTest, Testcontainers PostgreSQL 18): `dotnet test tests/Herring.Tests/Herring.Tests.csproj`
- Client checks (run from `src/Herring.Client/`): `npm run audit`, `npm run lint`, `npm run type-check`, `npm run test`, `npm run build`

## Rules and enforcement

When a mistake repeats, fix it at the highest level that works and update this table.

| Rule | Enforced by |
| --- | --- |
| Zero known NuGet vulnerabilities (direct or transitive, low and above) | `Directory.Build.props` (`NuGetAuditMode=all`, `WarningsAsErrors` `NU1901`–`NU1904`), `mise run audit`, `.github/workflows/ci.yml` |
| Zero known npm vulnerabilities (direct or transitive, low and above) | `src/Herring.Client/package.json` (`npm run audit`), `mise run audit`, `.github/workflows/ci.yml` |
| Minimum 7-day release age before adopting new dependency versions | `nuget.config` (`minPublishAgeHours="168"`), `src/Herring.Client/.npmrc` (`min-release-age=7`), and `.github/dependabot.yml` (`cooldown.default-days: 7`) |
| Backend layer boundaries and cross-slice isolation | `tests/Herring.Tests/Architecture/SliceArchitectureTests.cs` |
| Boundary enum parsing uses `EnumParsing.TryParseDefined<TEnum>` (no raw `Enum.Parse` or `Enum.TryParse`) | `SliceArchitectureTests.Application_and_Api_use_EnumParsing_instead_of_raw_Enum_Parse` |
| Every `ICommand` has a sibling FluentValidation `AbstractValidator<TCommand>` | `SliceArchitectureTests.Every_command_has_a_FluentValidation_validator` |
| Domain `Entity` types are `sealed` and Application handlers are `internal sealed` | `SliceArchitectureTests.Domain_entities_and_application_handlers_are_sealed` |
| Every `IEndpoint` calls `WithTags(...)` and `WithName(...)` | `SliceArchitectureTests.Every_endpoint_declares_WithTags_and_WithName` |
| No throwaway `*handoff*.md` files committed under `.scratch/` | `SliceArchitectureTests.Scratch_contains_no_committed_handoff_files` |
| Client features never import from `src/pages/` or a sibling feature's nested internals | `src/Herring.Client/src/architecture.spec.ts` |
| Use Nuxt UI v4 `U*` components directly, with no `App*` wrappers or `src/shared/ui/` (ADR-0007) | `src/Herring.Client/src/architecture.spec.ts` |
| Client specs assert user-visible outcomes without `wrapper.vm` or snapshots (ADR-0003) | `src/Herring.Client/src/architecture.spec.ts` |
| Client lint correctness and TypeScript strict checking | `npm run lint` (Oxlint) and `npm run type-check` (`vue-tsc --build`) |
| Settled state (closed round and closed vacancy) locks edit controls, phrase chips, and shortcuts | Seam tests in `ReviewView.spec.ts` and `VacancyDetailView.*.spec.ts`; doc rule in `docs/agents/vue.md` |
| Client `api.ts` DTOs match server contracts field-for-field, including optional fields on `PUT` payloads | Doc rule in `docs/agents/vue.md`; checked per slice |
| `UAlert` inside `flex-col` scroll containers carries `shrink-0` | Doc rule in `docs/agents/vue.md` (layout-dependent judgment) |
| Delete `.scratch/<feature>/` once shipped and permanent decisions live in `CONTEXT.md` and `docs/adr/` | Doc rule in `docs/agents/issue-tracker.md` |
| Flow-first test scope, traceability, and `CONTEXT.md` glossary terms | Doc rules in `docs/agents/testing.md` and `docs/agents/domain.md` (judgment) |

## Agent guides and skills

### Domain docs

Single-context repo. Read `CONTEXT.md` and relevant `docs/adr/` entries before changing domain language or boundaries. See `docs/agents/domain.md`.

### .NET architecture and coding

Read `docs/agents/dotnet.md` after `CONTEXT.md` and relevant ADRs. Backend slice conventions are owned by `.agents/skills/vertical-slice-dotnet/` (`add-feature`, `add-entity`, `add-tests`, `ca-review`) per ADR-0005. Use `.agents/skills/dotnet-skills/` as conditional playbooks when a task matches.

### Vue client development

Read `docs/agents/vue.md` after `CONTEXT.md` and relevant ADRs. Client slice conventions are owned by `.agents/skills/vue-feature-slices/` per ADR-0011. Nuxt UI v4 and Tailwind CSS v4 are the UI stack with `UApp` at the root per ADR-0007.

### PostgreSQL

Schema, constraints, indexing, JSONB, pooling, and query tuning are owned by `.agents/skills/postgresql-best-practices/` per ADR-0015. The project runs self-hosted PostgreSQL 18 (Compose, Testcontainers, on-prem). EF Core mechanics and migrations stay in `docs/agents/dotnet.md`.

### Issue tracker and triage

Active work items derive from `docs/discovery/03-user-stories.md` and live under `.scratch/<feature>/`. Delete a feature folder once its work ships. See `docs/agents/issue-tracker.md` and `docs/agents/triage-labels.md`.

### Testing

Flow-first test scope, traceability, and the critical spine live in `docs/agents/testing.md` (ADR-0003).

- Client specs: `src/Herring.Client/src/**/*.spec.ts` (Vitest, run from `src/Herring.Client/`).
- Server tests: `tests/Herring.Tests/**/*.cs` (xUnit, project `tests/Herring.Tests/Herring.Tests.csproj`).
