# Candidate review

Candidate review lets HR inspect one candidate's evidence (PDF CV or form answers, source email, contact details, requirements, and notes), toggle manual requirement reviews, commit triage decisions via buttons or keyboard shortcuts, and record hire outcomes on shortlisted candidates.

## Sub-features

- `review-open` opens a candidate row from a vacancy round into `/vacancies/:id/rounds/:roundId/review/:candidateId`.
- `review-requirements` toggles manual requirement review checkboxes and updates the confirmed counter.
- `review-notes` saves candidate notes in Editing Mode without firing Triage Mode decision shortcuts.
- `review-decide` commits `Shortlist` (`S`), `Flag` (`F`), or `Reject` (`R`) and auto-advances to the next candidate.
- `review-outcome` records a hire outcome (`Mark Hired`, `Mark Runaway`, `Mark Declined`, `Clear outcome`) on a shortlisted candidate.
- `review-settled-lock` locks editing controls and shortcuts on a closed round or closed vacancy.

## How to get to it (user POV)

- Click any candidate row (`Open <name> for review`) in the candidate table on `/vacancies/:id`.
- Press `Enter` or `Space` while a candidate row has focus.
- Navigate between candidates inside the review workspace using `Prev` (`ArrowLeft`) or `Next` (`ArrowRight`).

## Driving it with control-herring

Preconditions:

- Isolated run `$RUN_ID` is launched and `control-herring doctor --run "$RUN_ID"` passes.
- Seeded vacancy `Field Technician — Surabaya` has open Round 1 with `Budi Santoso — Strong Match` (`New`) and `Dewi Lestari — Shortlisted` (`Shortlisted`).

- **Open vacancy and candidate.** Navigate to `/` and open `Field Technician — Surabaya`, then click `Open Budi Santoso — Strong Match for review`:
  - `.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role link --name "Field Technician — Surabaya"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role row --name "Open Budi Santoso — Strong Match for review"`
  The review workspace loads with `Requirement review`, `Notes`, `Review actions`, and the PDF CV viewer.
- **Save notes.** Focus and fill `Candidate notes`, then choose `Save notes`:
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Candidate notes" --value "Strong PLC and safety track record."`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Save notes"`
  Wait for `Saved` in the Notes header.
- **Commit review decision.** Choose `Shortlist` (or press `s` in Triage Mode after leaving the textarea with `Escape`):
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Shortlist"`
  A `Candidate shortlisted successfully` toast appears and the workspace advances to the next candidate.
- **Verify persistence.** Navigate back to `Field Technician — Surabaya` (click the vacancy back link) and filter by `Shortlisted`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Shortlisted"`
  `Budi Santoso — Strong Match` appears under `Shortlisted` with the saved note visible in the `Notes` column.
- **Record hire outcome.** Reopen `Budi Santoso — Strong Match`, click `Hire outcome: Bench`, and click `Mark Hired`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role row --name "Open Budi Santoso — Strong Match for review"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Hire outcome: Bench"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role menuitem --name "Mark Hired"`
  The trigger updates to `Hire outcome: Hired`.
- **Proof.** Capture ARIA snapshot and screenshot of the updated review workspace and query the vacancy API to confirm `activeHires` incremented:
  - `.github/skills/verify-herring/scripts/control-herring browser snapshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/candidate-review/hired.aria.txt"`
  - `.github/skills/verify-herring/scripts/control-herring browser screenshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/candidate-review/hired.png"`
  - `.github/skills/verify-herring/scripts/control-herring api --run "$RUN_ID" --path /api/vacancies > "/tmp/herring-verify-evidence/$RUN_ID/candidate-review/vacancies.json"`

## Gotchas

- Pressing `s`, `f`, or `r` while `Candidate notes` or an edit input has focus types letters instead of committing a decision (Editing Mode). Press `Escape` first before testing Triage Mode shortcuts.
- Decision buttons (`Shortlist`, `Flag`, `Reject`) auto-advance to the next candidate in the current filter queue; navigate back or click `Prev` to inspect the candidate you just decided.
- Review decision buttons (`Shortlist`, `Flag`, `Reject`) lock while any hire outcome (`hired`, `runaway`, or `declined`) is recorded; choose `Clear outcome` to unlock them. Screened-out candidates cannot receive a hire outcome until rule edits resurface them.
- On a closed round (such as Round 1 of `Warehouse Supervisor — Bekasi`), `This round is closed` renders, review decision buttons disappear, and Notes are read-only, while `Hire outcome: Bench` remains active for shortlisted candidates until the vacancy closes.
- On a closed vacancy (`Product Designer`), both review actions and hire outcomes are hidden/locked.
