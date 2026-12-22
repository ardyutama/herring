# Intake rounds and promotion

Intake rounds and promotion let HR close an active round permanently, open the next sequential round, inspect settled rounds as read-only archives, and promote eligible (`new`, `flagged`, or undecided `shortlisted`) candidates from a closed round into the active round.

## Sub-features

- `rounds-manage` reveals the `Intake rounds` panel on single-round vacancies via `Manage rounds`.
- `rounds-close` permanently closes the active round and locks its review workspace.
- `rounds-create` opens the next round when no active round exists.
- `rounds-promote` moves selected eligible candidates from a closed round into the active round while preserving review status, notes, and requirement reviews.

## How to get to it (user POV)

- Open a vacancy on `/vacancies/:id`.
- Multi-round vacancies (`Warehouse Supervisor — Bekasi`) display the `Intake rounds` panel automatically; single-round vacancies show a `Manage rounds` header button.
- When an active round and at least one closed round exist, click `Promote from…` above the active round's candidate table.

## Driving it with control-herring

Preconditions:

- Isolated run `$RUN_ID` is launched and `control-herring doctor --run "$RUN_ID"` passes.
- Seeded vacancy `Warehouse Supervisor — Bekasi` has closed Round 1 (4 candidates: Dian Sutanto `new`, Ayu Kusuma `flagged`, Eko Pratama `shortlisted`, Fitri Lestari `rejected`) and open Round 2 `Returning applicants` (2 candidates).

- **Open multi-round vacancy.** Navigate to `/` and click `Warehouse Supervisor — Bekasi`:
  - `.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role link --name "Warehouse Supervisor — Bekasi"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Promote from…"`
  The `Intake rounds` section shows Round 1 (`Closed`, `4 candidates`) and Round 2 `Returning applicants` (`Open`, `2 candidates`).
- **Promote eligible candidate.** Click `Promote from…`, select `Promote Eko Pratama — Shortlisted`, and submit:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Promote from…"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Eko Pratama — Shortlisted"`
  Verify `Fitri Lestari — Rejected` does NOT appear in the promotable list (capture dialog snapshot first). Then check Eko Pratama and click `Promote selected`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role checkbox --name "Promote Eko Pratama — Shortlisted"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Promote selected"`
  Wait for `Eko Pratama — Shortlisted` to appear in Round 2's candidate table (`3 candidates` in Round 2, `3 candidates` in Round 1) with status `Shortlisted` and preserved note.
- **Close active round and open next round.** On `Intake rounds`, click `Close Round 2 — Returning applicants`, confirm `Close round`, then click `New round`, fill `Round name` with `Third wave`, and click `Open round`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Close Round 2"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Close round" --exact`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "New round"`
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Round name" --value "Third wave"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Open round"`
  Round 3 (`Third wave`) becomes the active `Open` round, and Round 2 is `Closed`.
- **Proof.** Reload `/vacancies/:id` (or navigate from `/` back into `Warehouse Supervisor — Bekasi`), capture ARIA snapshot and screenshot, and confirm round states via `GET /api/vacancies`:
  - `.github/skills/verify-herring/scripts/control-herring browser snapshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/rounds/after-round3.aria.txt"`
  - `.github/skills/verify-herring/scripts/control-herring browser screenshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/rounds/after-round3.png"`

## Gotchas

- `New round` is hidden while an active round is open (`AtMostOneActiveRound`). Close the active round first.
- Promotion is a move, not a copy: Round 1's candidate count decreases by the number of promoted candidates and Round 2's increases by the same count.
- `People Operations Specialist` starts with Round 1 already closed and no active round — useful for verifying the no-active-round empty state and opening Round 2 directly.
