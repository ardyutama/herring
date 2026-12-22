# Workflow

Standing process decisions for this repository. Read this file before planning or implementing a feature.

## Ticket shape

- Build vertical slices only. Each ticket cuts a narrow, complete path through schema, API, client, and tests. Do not split tickets horizontally into "all backend" and "all frontend".
- Size each ticket for one fresh context window.

## Work order inside a ticket

Work every ticket in this order:

1. **Backend slice.** Implement the domain model, EF Core migration if needed, Application command or query, validator, handler, and Web API endpoint.
2. **Frontend feature folder.** Implement the Vue feature under `src/Herring.Client/src/features/<feature>/` and wire it into its route page under `src/Herring.Client/src/pages/<page>/`.
3. **Tests.** Write backend and client seam tests after implementation in the same ticket.

## Testing stance

- Do not use TDD. Tests land after implementation inside the same ticket.
- Test scope, traceability, and the critical spine live in `docs/agents/testing.md` (ADR-0003).

## Architecture posture

- **Backend:** ASP.NET Core 11 monolith with Vertical Slice Architecture over Clean Architecture layers (`src/Herring.{Domain,Application,Infrastructure,Web.Api}`).
- **Frontend:** Vue 3 SPA with feature-first slices owned by `.agents/skills/vue-feature-slices/SKILL.md` (ADR-0011).
- **Local run:** `mise run dev` starts PostgreSQL 18 (`compose.yml` with local Docker secrets), the Web API, and the Vite client.
- **Verification:** `dotnet test tests/Herring.Tests/Herring.Tests.csproj` on the server; `npm run lint`, `npm run type-check`, `npm run test`, and `npm run build` in `src/Herring.Client/`.

## Sources of truth

- Domain language: `CONTEXT.md`
- Decisions: `docs/adr/`
- Backlog: `docs/discovery/03-user-stories.md`
- UI reference: `docs/discovery/05-ui-sketches.md`
- Active unshipped specs: `.scratch/<feature>/` (currently `.scratch/v3/` for deferred OCR and requirement matching; completed feature folders are removed once shipped)

