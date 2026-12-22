# 01. Lock review status when hire outcome is declined

**Status:** ready-for-agent
**Blocked by:** None

## Problem

`Candidate.ApplyReview` in `src/hr-sat.Domain/Domain/Candidates/Candidate.cs` (lines 202 to 204) blocks review-status changes only when `HireOutcome` is `Hired` or `Runaway`. It allows changing `ReviewStatus` to `Flagged` or `Rejected` while `HireOutcome` is `Declined`.

`CONTEXT.md` defines Hire Outcome as set only on shortlisted candidates and never altered by review-status decisions. The formal model in `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla` catches this gap under `OutcomeRequiresShortlisted` in 3 steps, and replaying those commands against `TestDbContext` reproduces it in product code.

## Reproduction

1. Create a candidate in an open intake round (`reviewStatus = new`, `hireOutcome = none`).
2. Run `UpdateCandidateReviewCommand` with `reviewStatus = "shortlisted"`.
3. Run `UpdateCandidateOutcomeCommand` with `outcome = "declined"`.
4. Run `UpdateCandidateReviewCommand` with `reviewStatus = "flagged"` or `"rejected"`.

The command succeeds and persists `reviewStatus = flagged` (or `rejected`) with `hireOutcome = declined`.

## Observable impact

- `CandidateListReader` (`src/hr-sat.Application/Features/Candidates/Shared/CandidateListReader.cs`, lines 48 to 50) counts `Declined` only when `ReviewStatus == CandidateReviewStatus.Shortlisted`, so `Counts.Declined` drops to `0` while the candidate row still stores `HireOutcome = Declined`.
- `contactability` (`src/hr-sat.Client/src/features/candidates/format.ts`, lines 76 to 86) blocks candidates with an outcome only when `reviewStatus === 'shortlisted'`, so a `(rejected, declined)` candidate becomes contactable.
- `CandidatePromotionRules.CanBePromoted` excludes any candidate with `HireOutcome != None`, so a `(flagged, declined)` candidate stays unpromotable without a visible outcome badge in non-shortlisted views.

## Expected fix

- Update `Candidate.ApplyReview` (`src/hr-sat.Domain/Domain/Candidates/Candidate.cs`, line 204) to reject review-status changes whenever `HireOutcome != CandidateHireOutcome.None` (covering `Hired`, `Runaway`, and `Declined`), or reject any status other than `Shortlisted` while `HireOutcome != CandidateHireOutcome.None`.
- Check client review controls in `src/hr-sat.Client/src/pages/review/` and `src/hr-sat.Client/src/features/review/` to confirm the UI communicates the lock clearly when `hireOutcome === 'declined'`.
- Update `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla` (`ReviewCandidate`) and `SKILL.md` so `OutcomeRequiresShortlisted` passes under `/statechart`.

## Acceptance criteria

- [ ] `Candidate.ApplyReview` rejects changing `ReviewStatus` away from `Shortlisted` while `HireOutcome` is `Declined`.
- [ ] Domain and handler tests in `tests/hr-sat.Tests/Candidates/HireOutcomeTests.cs` fail before the fix and pass after it.
- [ ] Client review specs verify behavior when `hireOutcome` is `declined`.
- [ ] `OutcomeRequiresShortlisted` holds in `/statechart` on `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla`.

## Comments
