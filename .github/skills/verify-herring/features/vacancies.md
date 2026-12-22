# Vacancies

Vacancies lets HR browse hiring efforts on `/`, filter by status and title, create a new vacancy with requirements and optional needed hires, edit an open vacancy, and permanently purge a vacancy.

## Sub-features

- `vacancies-list` loads seeded open vacancies with progress and hiring indicators.
- `vacancies-filter` switches between `Open`, `Closed`, and `All` chips and filters by title search.
- `vacancies-create` creates a new open vacancy with requirements and persists it across reloads.
- `vacancies-edit` updates an open vacancy's title or needed hires.
- `vacancies-purge` permanently deletes a vacancy after explicit confirmation.

## How to get to it (user POV)

- Open `/` directly in the browser.
- Click the `Vacancies` breadcrumb link from any vacancy detail page.
- Click `Add vacancy` in the page header (or `Add your first vacancy` when no vacancies exist).

## Driving it with control-herring

Preconditions:

- Isolated run `$RUN_ID` is launched and `control-herring doctor --run "$RUN_ID"` passes.
- No vacancy is titled `QA Verification Engineer`.

- **Open vacancy list.** Navigate to `/`. Run `.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /` and `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Field Technician — Surabaya"`. The `Vacancies` heading renders with open seeded vacancies visible and `Product Designer` hidden under the default `Open` filter.
- **Filter closed vacancies.** Choose the `Closed` chip. Run `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Closed"` and `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Product Designer"`. `Product Designer` appears with a `Closed` badge and no `Edit vacancy` action. Switch back to `Open` with `browser click --run "$RUN_ID" --role button --name "Open"`.
- **Open create dialog.** Choose `Add vacancy`. Run `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Add vacancy"` and `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "Create vacancy"`. The `Add vacancy` modal opens.
- **Fill vacancy form.** Enter title, needed hires, and first requirement. Run:
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Vacancy title" --value "QA Verification Engineer"`
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Needed hires" --value "3"`
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Requirement 1" --value "Automated Testing"`
  Capture the filled form before submission with `browser snapshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/vacancies/create-dialog.aria.txt"` and `browser screenshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/vacancies/create-dialog.png"`.
- **Submit creation.** Choose `Create vacancy`. Run `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Create vacancy"` and `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "QA Verification Engineer"`. The modal closes and `QA Verification Engineer` appears in the table.
- **Search and open detail.** Filter by title and follow the vacancy link. Run `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Search vacancies" --value "QA Verification"` and `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role link --name "QA Verification Engineer"`. The route transitions to `/vacancies/:id` showing heading `QA Verification Engineer` and `0/3 hired`.
- **Confirm persistence (second view).** Reload `/` and query the API. Run `.github/skills/verify-herring/scripts/control-herring browser goto --run "$RUN_ID" --path /`, `.github/skills/verify-herring/scripts/control-herring browser wait --run "$RUN_ID" --text "QA Verification Engineer"`, and `.github/skills/verify-herring/scripts/control-herring api --run "$RUN_ID" --path /api/vacancies > "/tmp/herring-verify-evidence/$RUN_ID/vacancies/vacancies-after-create.json"`. Both the reloaded UI and the API JSON contain `QA Verification Engineer` with `neededHires: 3`.
- **Capture final proof.** Run `.github/skills/verify-herring/scripts/control-herring browser snapshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/vacancies/list-after-create.aria.txt"` and `.github/skills/verify-herring/scripts/control-herring browser screenshot --run "$RUN_ID" --out "/tmp/herring-verify-evidence/$RUN_ID/vacancies/list-after-create.png"`.
- **Purge created vacancy.** Search for `QA Verification Engineer` so only its row is visible, click `Purge vacancy`, and confirm in the `Purge vacancy?` modal:
  - `.github/skills/verify-herring/scripts/control-herring browser fill --run "$RUN_ID" --role textbox --name "Search vacancies" --value "QA Verification Engineer"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Purge vacancy"`
  - `.github/skills/verify-herring/scripts/control-herring browser click --run "$RUN_ID" --role button --name "Purge vacancy" --exact`
  Wait for `No vacancies match these filters` and verify via `control-herring api --run "$RUN_ID" --path /api/vacancies` that `QA Verification Engineer` is gone.

## Gotchas

- The status filter defaults to `Open`, so closed vacancies such as `Product Designer` do not appear until `Closed` or `All` is clicked.
- Row action buttons (`Edit vacancy`, `Purge vacancy`) render for every row; filter the table to the target row before clicking `Purge vacancy` so the button match is unambiguous.
- At least one non-empty requirement is required by validation (`vacancyFormSchema`); leaving `Requirement 1` empty blocks creation.
- Do not rely on the modal closing as proof of persistence — always reload `/` or inspect `GET /api/vacancies`.
