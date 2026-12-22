---
name: verify-herring
description: "Launch an isolated Herring stack (PostgreSQL 18, ASP.NET Core Web API, Vue 3 Vite client, and headless Chrome), drive real HR workflows through the browser, and capture durable proof artifacts. Use whenever proving UI, API, or vertical-slice changes in Herring."
---

# Verify Herring

Drive the real `Herring` web application end to end on an isolated stack — ephemeral PostgreSQL 18 container, ASP.NET Core Web API (`Herring.Web.Api`), Vue 3 + Nuxt UI client (`Herring.Client`), and headless Chrome over CDP — without touching the developer's local `herring-dev` database, ports (`5432`, `5086`, `5173`), or `private-files/` directory.

Read [the feature map](./features/README.md) before driving a feature.

## Surface

- **Primary surface:** Vue 3 SPA (`/` vacancy list, `/vacancies/:id` vacancy detail & round management, `/vacancies/:id/rounds/:roundId/review/:candidateId` candidate review workspace).
- **Secondary surface:** REST JSON API under `/api/*` (used as a read-only second view to confirm persisted database state alongside browser reload proof).
- **Isolation:** Fully side-by-side safe. Each `--run <run-id>` allocates free ephemeral localhost ports, its own Docker container (`herring-verify-<run-id>`), its own `FileStorage__RootPath` (`/tmp/herring-verify/<run-id>/private-files`), a temporary Vite proxy config, and an isolated Chrome profile. Never drive a developer's `mise run dev` instance (`localhost:5173` / `localhost:5086`).

## Prerequisites

- Docker daemon running (`docker info` succeeds) with `postgres:18-alpine` pullable/cached.
- .NET 11 SDK (`dotnet --version`) and `mise` (provides .NET 11 and Node 24 for `control-herring` and `src/Herring.Client`).
- Google Chrome or Chromium installed (auto-detected at `/Applications/Google Chrome.app/...` on macOS or via `CHROME_BIN`).

## Launch

Start an isolated verification instance from a completely empty PostgreSQL 18 database (automatically builds `Herring.Web.Api`, installs `src/Herring.Client/node_modules` if missing, runs EF Core `Database.MigrateAsync()`, and runs `AppDbContextSeeder.SeedAsync()`):

```sh
RUN_ID="verify-$(date +%Y%m%d-%H%M%S)"
.github/skills/verify-herring/scripts/control-herring launch --run "$RUN_ID"
```

Readiness is proven before `launch` returns:

1. PostgreSQL accepts `SELECT 1` inside the container.
2. `GET <apiUrl>/api/vacancies` returns HTTP `200` with all four seeded vacancies (`Field Technician — Surabaya`, `Warehouse Supervisor — Bekasi`, `People Operations Specialist`, `Product Designer`).
3. Both `GET <uiUrl>/` and `GET <uiUrl>/api/vacancies` return HTTP `200` through the isolated Vite proxy.
4. Headless Chrome exposes an active CDP page target.

If any startup step fails, `launch` tears down everything it created before exiting non-zero.

## Doctor

Run this read-only health check immediately after `launch` and whenever anything looks off:

```sh
.github/skills/verify-herring/scripts/control-herring doctor --run "$RUN_ID"
```

`doctor` verifies:

- The run's `gitCommit` matches `git rev-parse HEAD` (catches stale builds).
- The exact Docker container `herring-verify-<run-id>` is running.
- The exact `apiPid`, `uiPid`, and `chromePid` recorded in `/tmp/herring-verify/<run-id>/state.json` are alive.
- `GET <uiUrl>/api/vacancies` responds `200` with valid JSON through the UI proxy.
- Chrome CDP responds on `/json/version`.

## Drive

Drive the browser through `control-herring browser` using ARIA roles, accessible names, routes, and real keyboard events — never pixel coordinates or DOM index selectors.

```sh
# Navigate and wait for seeded content
.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /
.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Field Technician — Surabaya"

# Click, fill, press real keys, and upload files
.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Add vacancy"
.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Vacancy title" --value "QA Inspector"
.github/skills/verify-herring/scripts/control-herring browser press --run "$RUN_ID" --key "s"
.github/skills/verify-herring/scripts/control-herring browser upload --run "$RUN_ID" --file /tmp/sample.csv
```

Follow the exact journeys in [the feature map](./features/README.md):

- [Vacancies](./features/vacancies.md)
- [Candidate review](./features/candidate-review.md)
- [Intake rounds and promotion](./features/intake-rounds-and-promotion.md)
- [Candidate import and screening](./features/candidate-import-and-screening.md)
- [Prepared messages](./features/prepared-messages.md)

## Evidence

Save every proof artifact under `/tmp/herring-verify-evidence/<run-id>/<feature>/`:

```sh
EVIDENCE="/tmp/herring-verify-evidence/$RUN_ID/vacancies"
.github/skills/verify-herring/scripts/control-herring browser snapshot --run "$RUN_ID" --out "$EVIDENCE/after-save.aria.txt"
.github/skills/verify-herring/scripts/control-herring browser screenshot --run "$RUN_ID" --out "$EVIDENCE/after-save.png"
.github/skills/verify-herring/scripts/control-herring api --run "$RUN_ID" --path /api/vacancies > "$EVIDENCE/vacancies-api.json"
```

Proof standards:

- Exercise the real user path (browser UI clicks, fills, uploads, keyboard shortcuts) — never mutate state through direct DB writes or synthetic endpoints.
- Capture both the user action and the resulting state (before/after or intermediate dialog + settled view), not only the final screen.
- Confirm every mutation through a read-only second view: navigate away and reload, or query `control-herring api --run "$RUN_ID" --method GET --path ...`, to prove PostgreSQL persistence.
- Confirm evidence files still exist on disk **after** `cleanup` finishes.

## Cleanup

Always run cleanup at the end of every run — including failed iterations — so containers and ports are never stranded:

```sh
.github/skills/verify-herring/scripts/control-herring cleanup --run "$RUN_ID"
```

`cleanup` kills only the exact process groups recorded in `/tmp/herring-verify/<run-id>/state.json`, removes only the exact Docker container `herring-verify-<run-id>`, and deletes `/tmp/herring-verify/<run-id>/`. It never kills by process name and **never touches `/tmp/herring-verify-evidence/<run-id>/`**.

## Helpers

- **`.github/skills/verify-herring/scripts/control-herring`** — Executable wrapper invoking `mise exec -- node control-herring.mjs` (zero npm dependencies; uses Node 24's built-in `WebSocket` and `fetch` over Chrome DevTools Protocol).
  - `launch [--run <id>]` — Boot isolated Postgres 18, API, Vite proxy, and headless Chrome; wait for migrations + seed data.
  - `doctor --run <id>` — Read-only liveness, revision, proxy, and CDP check.
  - `browser goto --run <id> --path <route>` — Navigate to a route on the isolated UI.
  - `browser wait --run <id> --text <substring> [--timeout <ms>]` — Wait for visible text.
  - `browser click --run <id> --role <role> --name <name> [--exact]` — Click a visible enabled accessible element.
  - `browser fill --run <id> --role <role> --name <name> --value <val>` — Fill an accessible input/textarea and emit Vue `input`/`change` events.
  - `browser press --run <id> --key <key>` — Dispatch a real CDP keyboard event (supports `s`, `f`, `r`, `n`, `Escape`, `ArrowLeft`, `ArrowRight`, `Enter`, `?`, `Shift+H`, `Shift+D`, `Shift+U`).
  - `browser upload --run <id> --file <path> [--selector <css>]` — Attach a local file to `<input type="file">`.
  - `browser snapshot --run <id> --out <file>` — Write URL, title, and indented ARIA accessibility tree.
  - `browser screenshot --run <id> --out <file>` — Write full-viewport PNG screenshot.
  - `api --run <id> [--method GET] --path </api/...>` — Read-only API check against the isolated instance.
  - `cleanup --run <id>` — Stop processes and container, delete runtime dir, preserve evidence dir.
