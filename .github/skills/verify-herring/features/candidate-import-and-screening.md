# Candidate import and screening

Candidate import and screening let HR upload `.eml` files or a Google Forms `.csv` export into the active round, bind ordinal columns in Guided Form Layout setup on the first CSV import, configure text-based Screening Rules with live preview counts, and inspect screened-out candidates via the `Show screened out` toggle without deleting anyone.

## Sub-features

- `import-open` opens the `Import candidates` dialog on a vacancy with an active round.
- `import-csv-guided-layout` routes the first CSV upload into `Set up the form layout to finish importing`, binds `Name` and `Contact email`, and completes the import.
- `screening-rules-edit` opens `Screening rules`, adds a rule with live preview count, and saves it to reclassify active-round form candidates.
- `screening-toggle` hides screened-out candidates by default behind a count badge and reveals them with `Show screened out` and fired-rule chips.

## How to get to it (user POV)

- Open an open vacancy with an active round on `/vacancies/:id` and click `Import candidates` in the header (or the empty-round import call to action).
- After at least one form CSV has been mapped, click `Screening rules` in the `Screening` card or the `Edit layout` icon button inside the `Form layout` card.
- Toggle `Show screened out` in the candidate toolbar.

## Driving it with control-herring

Preconditions:

- Isolated run `$RUN_ID` is launched and `control-herring doctor --run "$RUN_ID"` passes.
- A temporary CSV fixture exists outside the repo, for example `/tmp/herring-verify-sample.csv`:
  ```csv
  Timestamp,Full Name,Email Address,Willing to Relocate
  2026-09-16T10:00:00Z,Rina Kusuma,rina@example.com,No
  2026-09-16T11:00:00Z,Hendra Wijaya,hendra@example.com,Yes
  ```
- Seeded vacancy `Field Technician — Surabaya` has open Round 1 and no saved Form Layout yet.

- **Open Import dialog.** Open `Field Technician — Surabaya` and choose `Import candidates`:
  - `.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role link --name "Field Technician — Surabaya"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Import candidates"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Import candidates"`
- **Upload CSV to trigger Guided Setup.** Attach `/tmp/herring-verify-sample.csv` to the file input inside the drop zone:
  - `.github/skills/verify-herring/scripts/control-herring browser upload --run "$RUN_ID" --file /tmp/herring-verify-sample.csv`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Set up the form layout to finish importing"`
  The non-dismissible Guided Setup modal opens with `Import of "herring-verify-sample.csv" is waiting.`.
- **Bind required roles and save.** Bind `Name` to `1 · Full Name` and `Contact email` to `2 · Email Address`, then choose `Save layout & import`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role combobox --name "Name"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role option --name "1 · Full Name"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role combobox --name "Contact email"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role option --name "2 · Email Address"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Save layout & import"`
  Wait for `Hendra Wijaya` and `Rina Kusuma` to appear in the candidate list and for `Screening rules` to become enabled.
- **Configure a screening rule.** Open `Screening rules`, click `Add rule`, select column `3 · Willing to Relocate`, operator `equals`, value `No`, verify the live preview reads `Would screen out 1 of 2 form candidates in the active round.`, and click `Save rules`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Screening rules"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Add rule"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role combobox --name "Rule 1 column"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role option --name "3 · Willing to Relocate"`
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Rule 1 value" --value "No"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Would screen out 1 of 2 form candidates"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Save rules"`
- **Verify screened-out toggle and proof.** Confirm `Rina Kusuma` is hidden from the default list while the screened-out badge reads `1`, then toggle `Show screened out`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role checkbox --name "Show screened out"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Rina Kusuma"`
  Confirm `Rina Kusuma` renders with a rule chip and no `Delete candidate` button. Capture ARIA snapshot and screenshot under `/tmp/herring-verify-evidence/$RUN_ID/import-screening/`.

## Gotchas

- `Screening rules` starts disabled (`Import form responses to set up screening rules.`) until a CSV has established a Form Layout header snapshot.
- Ordinal `0` is always Google Forms `Timestamp` and is never bound to a role.
- `Show screened out` is disabled when `counts.screenedOut === 0`; add and save a matching rule before toggling it.
- Screened-out form candidates never have a `Delete candidate` action. Attempting to remove one via the API returns HTTP `409 Conflict` (`Candidates.ScreenedOut`).
- Candidates with a recorded hire outcome (`hired`, `runaway`, or `declined`) are exempt from screening rules and never count as screened out in rule previews.
- Clean up any temporary CSV file created under `/tmp/` once the verification finishes.
