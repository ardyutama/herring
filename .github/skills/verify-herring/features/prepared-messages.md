# Prepared messages

Prepared messages generates personalized emails from a vacancy's Shortlisted and Rejected email templates for every contactable candidate in the viewed round, naming who was excluded and why (`Needs an email address`, undecided, or hire outcome already recorded).

## Sub-features

- `messages-open` opens the `Prepared Messages` modal for the whole round or a single candidate.
- `messages-contactability` lists contactable candidates (Bench and Rejected with email) and surfaces excluded candidates with exact reasons.
- `messages-render` resolves `{{candidate_name}}` and `{{vacancy_title}}` placeholders in subject and body.
- `messages-templates` switches to the `Edit Templates` tab inside `Prepared Messages` to inspect or edit Shortlisted and Rejected templates.

## How to get to it (user POV)

- Click `Send email` in the header of `/vacancies/:id`.
- Click `Prepared Messages` in the sidebar navigation while viewing a vacancy route.
- Click the per-row `Send email` icon button on a contactable candidate row in the candidate list.

## Driving it with control-herring

Preconditions:

- Isolated run `$RUN_ID` is launched and `control-herring doctor --run "$RUN_ID"` passes.
- Seeded vacancy `Field Technician — Surabaya` has both `Shortlisted` and `Rejected` templates, contactable candidates `Dewi Lestari — Shortlisted` (`dewi.lestari@example.com`) and `Rudi Hartono — Rejected` (`rudi.hartono@example.com`), plus `New`/`Flagged` undecided candidates.

- **Open vacancy detail.** Navigate to `/` and open `Field Technician — Surabaya`:
  - `.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role link --name "Field Technician — Surabaya"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Send email"`
- **Open Prepared Messages.** Click `Send email` in the vacancy header (or click the `Prepared Messages` link in the sidebar):
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Send email"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Prepared Messages"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Next steps for Dewi Lestari"`
  The modal shows rendered messages for `Dewi Lestari — Shortlisted` (shortlisted template) and `Rudi Hartono — Rejected` (rejected template), an exclusion summary for undecided candidates, and `Open in mail client` + `Copy` actions for each row.
- **Capture Prepared Messages proof.** Capture ARIA snapshot and screenshot while the rendered messages are visible:
  - `.github/skills/verify-herring/scripts/control-herring browser snapshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/prepared-messages/dialog.aria.txt"`
  - `.github/skills/verify-herring/scripts/control-herring browser screenshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/prepared-messages/dialog.png"`
- **Open template editor.** Switch to the `Edit Templates` tab inside `Prepared Messages`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role tab --name "Edit Templates"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Shortlisted template"`
  - `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Rejected template"`
  Both `Shortlisted template` and `Rejected template` sections appear inline with their subject and body fields.
- **Close dialog.** Close `Prepared Messages` with `Done`:
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Done"`

## Gotchas

- `Warehouse Supervisor — Bekasi` only seeds a `Shortlisted` template (no `Rejected` template), so opening Prepared Messages on Round 1 surfaces the `No rejected template yet` amber alert with a `Create template` CTA that switches to the `Edit Templates` tab.
- Do not click `Open in mail client` in headless Chrome (`mailto:` opens an external protocol handler); verify the rendered `mailto:` link presence via the ARIA snapshot instead.
- A shortlisted candidate with a recorded hire outcome (`hired`, `runaway`, or `declined`) is excluded from contactable candidates and counted under outcome exclusions.
