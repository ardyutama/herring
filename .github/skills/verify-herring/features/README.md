# Herring verification map

This directory is the maintained source for verifying the user-facing behavior of `Herring`. Read this index before driving the app, then follow the matching feature file as the recipe.

## Baseline preconditions

- Launch an isolated run with `.github/skills/verify-herring/scripts/control-herring launch --run "$RUN_ID"`.
- Run `.github/skills/verify-herring/scripts/control-herring doctor --run "$RUN_ID"` and require `ok: true` with matching `gitCommit`, live container, live API/UI/Chrome processes, and `vacancyCount >= 4`.
- Seeded vacancies created automatically on startup by `AppDbContextSeeder.SeedAsync`:
  - `Field Technician — Surabaya` (Open, Round 1 open, 7 email candidates across New/Flagged/Shortlisted/Rejected + Maya Putri with no contact email + Joko Prasetyo with 2 PDFs, Shortlisted and Rejected email templates).
  - `Warehouse Supervisor — Bekasi` (Open, Round 1 closed with 4 candidates including promotable Dian Sutanto / Ayu Kusuma / Eko Pratama and non-promotable Rejected Fitri Lestari; Round 2 `"Returning applicants"` open with 2 candidates including returning applicant Ayu Kusuma; Shortlisted email template).
  - `People Operations Specialist` (Open, Round 1 closed, 0 candidates, no active round).
  - `Product Designer` (Closed vacancy, Round 1 closed, 2 read-only candidates).
- Never drive a developer's `mise run dev` instance (`localhost:5173` / `localhost:5086`).

## Driving conventions

- Start every recipe from the baseline state unless its preconditions say otherwise.
- Prefer ARIA roles and accessible names over CSS selectors or DOM positions.
- Treat every command as literal and keep quoted labels unchanged.
- Run all browser interactions through `.github/skills/verify-herring/scripts/control-herring browser ...`.
- Use `.github/skills/verify-herring/scripts/control-herring api --run "$RUN_ID" --path ...` only as a read-only second view to verify stored persistence.
- Store evidence under `/tmp/herring-verify-evidence/$RUN_ID/<feature>/`. Cleanup removes runtime containers and scratch files, never evidence.

## Proof and skip reporting

- Capture the user action and the resulting state, not only the final screen.
- UI proof includes an ARIA snapshot (`*.aria.txt`) and a PNG screenshot (`*.png`) showing the page identity and resulting state.
- Mutation proof includes a read-only second view (browser reload or `GET /api/...`) confirming persisted database state.
- Record the feature ID and entry point used alongside every artifact.
- Report an unreachable path with the attempted command and unmet precondition. Never weaken a journey to make it pass.

## Feature entry contract

Each feature file starts with an H1 title and one paragraph describing the user-visible behavior. It uses exactly four H2 sections in this order:

1. `Sub-features` lists short IDs with one line for each behavior.
2. `How to get to it (user POV)` lists every user entry point.
3. `Driving it with control-herring` starts with `Preconditions:` and pairs each user action with an exact command and observable result.
4. `Gotchas` lists traps that can waste or invalidate a verification run.

## Features

- [Vacancies](./vacancies.md) covers creating, filtering/searching, editing, closing/reopening, and purging vacancies on `/`.
- [Candidate review](./candidate-review.md) covers reviewing candidates, toggling requirements, saving notes, keyboard shortcuts, and hire outcomes on `/vacancies/:id/rounds/:roundId/review/:candidateId`.
- [Intake rounds and promotion](./intake-rounds-and-promotion.md) covers closing an active round, opening a new round, verifying settled read-only locks, and promoting eligible candidates from a closed round.
- [Candidate import and screening](./candidate-import-and-screening.md) covers uploading `.eml` and Google Forms `.csv` files, guided Form Layout setup, configuring Screening Rules, and toggling `Show screened out`.
- [Prepared messages](./prepared-messages.md) covers opening Prepared Messages for a round, inspecting contactable vs excluded candidates, verifying rendered template placeholders, and editing templates.
