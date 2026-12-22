# Verification findings

Audit of `.github/skills/verify-vacancy-lifecycle/` and `.github/skills/verify-hr-sat/` at commit `476907a`.

This folder tracks two verified backend lifecycle bugs found by `verify-vacancy-lifecycle` and one verification-skill maintenance ticket caused by the Herring UI commits (`7d34857` through `476907a`).

## Sequence

1. [01. Lock review status when hire outcome is declined](issues/01-declined-outcome-review-lock.md).
2. [02. Reconcile active hires and screening disposition](issues/02-screened-out-active-hires-consistency.md).
3. [03. Refresh verification skills after Herring UI changes](issues/03-refresh-verification-skills-after-herring-ui.md).

## Cleanup

Delete `.scratch/verification-findings/` once all three tickets ship and `.github/skills/verify-vacancy-lifecycle/SKILL.md` updates its sync commit.
