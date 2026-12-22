# 02. Reconcile active hires and screening disposition

**Status:** needs-triage
**Blocked by:** None

## Problem

`VacancyProgress` and `CandidateListReader` disagree on hired form candidates who match a newly tightened screening rule.

`UpsertScreeningRulesCommandHandler` calls `ActiveRoundScreeningRefresher.RefreshAsync`, which sets `ScreenedOut = true` on any active-round form candidate matching the new rule set, including candidates with `HireOutcome == Hired`. `VacancyProgress` (`src/hr-sat.Application/Features/Vacancies/VacancyProgress.cs`, lines 38 and 71) counts `ActiveHires` with `c.HireOutcome == CandidateHireOutcome.Hired` and omits `!c.ScreenedOut`. `CandidateListReader` (`src/hr-sat.Application/Features/Candidates/Shared/CandidateListReader.cs`, lines 40 to 42) counts `Hired` with `!candidate.ScreenedOut && candidate.ReviewStatus == CandidateReviewStatus.Shortlisted && candidate.HireOutcome == CandidateHireOutcome.Hired`.

The formal model in `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla` catches this contradiction under `ActiveHiresConsistentWithVisibleList` in 3 steps, and replaying those commands against `TestDbContext` reproduces it in product code.

## Reproduction

1. Import a form candidate into an open intake round with a cell value that passes current rules.
2. Run `UpdateCandidateReviewCommand` with `reviewStatus = "shortlisted"`.
3. Run `UpdateCandidateOutcomeCommand` with `outcome = "hired"`.
4. Run `UpsertScreeningRulesCommand` with a rule matching that candidate's stored form cell.

## Observable impact

- `VacancyProgress.GetDetailsAsync` reports `Progress.TotalCandidates = 0` and `Hiring.ActiveHires = 1`, which can mark the vacancy as `Filled` while showing zero visible candidates.
- `CandidateListReader.ReadAsync` reports `Counts.Hired = 0` and `Counts.ScreenedOut = 1`, hiding the hired candidate from the default list and from the `Hired` outcome filter.

## Decision needed

Choose one domain policy before coding:

1. **Exempt decided hires from screening disposition.** Candidates with a recorded hire outcome (or non-`New` review decision) cannot become `ScreenedOut`, and screened-out candidates cannot receive a `HireOutcome` without first resurfacing.
2. **Keep screening rules strictly computed over raw cells, and align read counts.** Document in `CONTEXT.md` and ADR-0014 whether a screened-out hired candidate counts in both `VacancyProgress.ActiveHires` and `CandidateListReader.Counts.Hired`, or in neither.

## Acceptance criteria

- [ ] Domain policy recorded in `CONTEXT.md` and ADR-0014 (if amended).
- [ ] `VacancyProgress.ActiveHires` and `CandidateListReader.Counts.Hired` report the same count after screening-rule edits.
- [ ] Backend tests in `tests/hr-sat.Tests/` cover the 3-step sequence and fail without the fix.
- [ ] `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla` and `SKILL.md` reflect the chosen rule, and `ActiveHiresConsistentWithVisibleList` holds in `/statechart`.

## Comments
