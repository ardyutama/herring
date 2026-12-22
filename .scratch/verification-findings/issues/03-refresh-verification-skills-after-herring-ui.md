# 03. Refresh verification skills after Herring UI changes

**Status:** ready-for-agent
**Blocked by:** None

## Problem

Herring UI commits `7d34857` through `476907a` renamed buttons, moved template editing into an inline tab, and added a sidebar entry point. Three recipes in `.github/skills/verify-hr-sat/features/` now fail against `HEAD`. Commit `b3e0794` also stripped comments from `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla`, leaving a stale header-comment instruction in `.github/skills/verify-vacancy-lifecycle/SKILL.md`.

## Drifted items

- `.github/skills/verify-hr-sat/features/prepared-messages.md`
  - Replace `"Send email to all candidates"` with `"Send email"` (`src/hr-sat.Client/src/pages/vacancy-detail/VacancyDetailView.vue`, line 491) and add the `"Prepared Messages"` sidebar link (`src/hr-sat.Client/src/App.vue`, line 216).
  - Replace the `"Edit templates"` button and separate `"Email templates"` modal step with the inline `"Edit Templates"` `role="tab"` inside `"Prepared Messages"` (`src/hr-sat.Client/src/features/prepared-messages/components/PreparedMessageListDialog.vue`, lines 80 and 124).
- `.github/skills/verify-hr-sat/features/candidate-review.md`
  - Replace `"Set hire outcome"` with `"Hire outcome: Bench"` (`src/hr-sat.Client/src/features/review/components/ReviewActionBar.vue`, lines 74, 75, and 181).
- `.github/skills/verify-hr-sat/features/candidate-import-and-screening.md`
  - Replace the reference to a `"Form layout"` header button with the `"Edit layout"` icon button inside the Form layout card (`src/hr-sat.Client/src/features/form-layout/components/FormLayoutSummary.vue`, lines 69 to 72).
- `.github/skills/verify-vacancy-lifecycle/SKILL.md`
  - Remove the instruction to update a sync-commit header comment in `VacancyLifecycle.tla` (or restore that comment in `VacancyLifecycle.tla`).

## Acceptance criteria

- [ ] Every selector, role, and visible label in `.github/skills/verify-hr-sat/features/*.md` matches `HEAD`.
- [ ] Run `.github/skills/verify-hr-sat/scripts/control-hr-sat` end to end on the updated `prepared-messages` and `candidate-review` journeys and confirm both pass with evidence retained after cleanup.
- [ ] `.github/skills/verify-vacancy-lifecycle/SKILL.md` matches `VacancyLifecycle.tla` with no stale header-comment instruction.

## Comments
