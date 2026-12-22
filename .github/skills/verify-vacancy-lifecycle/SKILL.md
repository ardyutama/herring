---
name: verify-vacancy-lifecycle
description: "Formally model-check the hr-sat Vacancy, IntakeRound, and Candidate lifecycle state machine (settled rounds, closed vacancies, hire outcomes, screening verdicts, candidate deletion, and promotion) with TLA+ and /statechart. Use before or after changing Vacancy, IntakeRound, Candidate, promotion, screening refresh, VacancyProgress, or CandidateListReader lifecycle rules."
---

# Verify Vacancy, Intake Round, and Candidate Lifecycle

This skill formally checks the cross-operation lifecycle invariants of `hr-sat` using TLA+ (`VacancyLifecycle.tla`) and the pstack `/statechart` skill. Unit tests check individual transitions; this check exhaustively explores every reachable sequence of vacancy, round, review, hire-outcome, screening-rule, deletion, import, and promotion commands within its bound.

## Sync commit and covered code

- **Sync commit:** `216de4571106ba43fc9f04ac70eeabd1d710e649`
- **Model files (in this skill directory):**
  - `VacancyLifecycle.tla` — TLA+ specification mirroring each command handler's exact guards and mutations
  - `VacancyLifecycle.cfg` — TLC configuration (`MaxRounds = 2`, 9 invariants)
  - `VacancyLifecycle.view.mjs` — Plain-English statechart view for `/statechart`

### Covered source files and functions

Check whether a change touches the verified model by running:

```sh
git diff 216de4571106ba43fc9f04ac70eeabd1d710e649..HEAD -- \
  src/hr-sat.Domain/Domain/Vacancies/Vacancy.cs \
  src/hr-sat.Domain/Domain/Vacancies/VacancyLifecycleRules.cs \
  src/hr-sat.Domain/Domain/Vacancies/VacancyRoundRules.cs \
  src/hr-sat.Domain/Domain/Vacancies/VacancyPromotionRules.cs \
  src/hr-sat.Domain/Domain/IntakeRounds/IntakeRound.cs \
  src/hr-sat.Domain/Domain/Candidates/Candidate.cs \
  src/hr-sat.Domain/Domain/Candidates/CandidateReviewTransitions.cs \
  src/hr-sat.Domain/Domain/Candidates/CandidateHireOutcomeTransitions.cs \
  src/hr-sat.Domain/Domain/Candidates/CandidatePromotionRules.cs \
  src/hr-sat.Application/Features/Shared/VacancyWrite.cs \
  src/hr-sat.Application/Features/Shared/RoundWrite.cs \
  src/hr-sat.Application/Features/Shared/ActiveRoundScreeningRefresher.cs \
  src/hr-sat.Application/Features/ScreeningRules/Upsert/UpsertScreeningRulesCommandHandler.cs \
  src/hr-sat.Application/Features/Candidates/PromoteCandidates/PromoteCandidatesCommandHandler.cs \
  src/hr-sat.Application/Features/Candidates/Delete/DeleteCandidateCommandHandler.cs \
  src/hr-sat.Application/Features/Vacancies/VacancyProgress.cs \
  src/hr-sat.Application/Features/Candidates/Shared/CandidateListReader.cs \
  src/hr-sat.Client/src/features/candidates/format.ts
```

Specific functions mapped 1-to-1 in `VacancyLifecycle.tla`:

| TLA+ Action / Projection | Covered Code |
| --- | --- |
| Atomicity (one step per command) | `VacancyWrite.ExecuteLockedAsync`, `AppDbContext.FindVacancyForUpdateAsync` (`SELECT ... FOR UPDATE`) |
| `CloseVacancy`, `ReopenVacancy` | `Vacancy.Close`, `Vacancy.Reopen`, `VacancyLifecycleRules.Close`, `VacancyLifecycleRules.Reopen` |
| `CloseRound`, `CreateRound` | `Vacancy.CloseRound`, `Vacancy.CreateRound`, `VacancyRoundRules.*`, `IntakeRound.Close` |
| `UpsertScreeningRules` | `UpsertScreeningRulesCommandHandler.Handle`, `Vacancy.UpsertScreeningRules`, `ActiveRoundScreeningRefresher.RefreshAsync` |
| `ReviewCandidate` | `UpdateCandidateReviewCommandHandler.Handle`, `Vacancy.ReviewCandidate`, `Candidate.ApplyReview`, `CandidateReviewTransitions.Validate` |
| `SetHireOutcome` | `UpdateCandidateOutcomeCommandHandler.Handle`, `Vacancy.SetCandidateHireOutcome`, `Vacancy.EnsureCanRecordHireOutcome`, `Candidate.SetHireOutcome`, `CandidateHireOutcomeTransitions.Calculate` |
| `PromoteCandidate` | `PromoteCandidatesCommandHandler.Handle`, `Vacancy.PromoteCandidates`, `VacancyPromotionRules.ValidatePromotion`, `CandidatePromotionRules.CanBePromoted`, `Candidate.PromoteTo` |
| `DeleteCandidate` | `DeleteCandidateCommandHandler.Handle`, `Vacancy.EnsureCanRemoveCandidate` |
| `ImportFormCandidate` | `ImportFormCommandHandler.Handle`, `FormImportPipeline.AddNewCandidate`, `Vacancy.EnsureCanReceiveCandidateImport` |
| `VacancyProgressActiveHires` | `VacancyProgress.GetSummariesAsync`, `VacancyProgress.GetDetailsAsync` |
| `CandidateListVisibleHired` | `CandidateListReader.ReadAsync` (plus `contactability()` in `src/hr-sat.Client/src/features/candidates/format.ts`) |

## Verified properties

| Invariant | Promise (plain English) | Harm if broken |
| --- | --- | --- |
| `AtMostOneActiveRound` | A vacancy has at most one open intake round at any time. | `Vacancy.ActiveRound` (`SingleOrDefault`) throws `InvalidOperationException`, breaking imports, layout edits, and promotions. |
| `ClosedRoundNeverReopens` | Once an intake round closes, it stays closed forever. | Settled historical waves could be reopened and rewritten retroactively. |
| `SettledRoundReviewDataImmutable` | Once a round closes, its candidates' review status and screening verdict cannot change, no candidate can be deleted from it, and no candidate can enter it. | Rule edits, retries, or deletes would silently corrupt archived wave decisions. |
| `ClosedVacancyFrozen` | While a vacancy is closed, no round, screening rule, review, hire-outcome, deletion, import, or promotion mutation succeeds until the vacancy is explicitly reopened. | Frozen hiring records and shortage totals would drift after HR closed the vacancy. |
| `PromotionEligibilityAndTarget` | Promotion moves only `new`, `flagged`, or `shortlisted` candidates with `hireOutcome = none` from a closed round into the open active round while the vacancy is open, recomputing their screening verdict under the active rule set. | Rejected or decided-outcome candidates could leak into new waves or carry stale frozen screening verdicts. |
| `ScreenedOutCandidateNeverDeleted` | A screened-out form candidate cannot be deleted until rule edits resurface them. | Screened-out applicants would be permanently erased, violating ADR-0014's reversible audit-trail guarantee. |
| `OutcomeRequiresShortlisted` | Any candidate carrying a non-`none` hire outcome (`hired`, `runaway`, or `declined`) must have `reviewStatus = shortlisted`. | `CandidateListReader` drops the candidate from outcome counts and filters, `contactability()` can email a `(rejected, declined)` candidate, and a `(flagged, declined)` candidate becomes unpromotable. |
| `ActiveHiresConsistentWithVisibleList` | The vacancy's `ActiveHires` count (used for `Filled` and `Shortage`) must equal `CandidateListReader`'s visible `Hired` count. | A vacancy can report `ActiveHires = 1` (`Filled`) while the candidate list hides the candidate as screened out and shows `0` visible candidates and `0` hired. |

## Scope, bounds, and assumptions

- **Bounds:** 1 vacancy, `MaxRounds = 2` intake rounds (covers round closure, gap between rounds with no active round, opening a new round, and promotion across rounds), 1 form-sourced candidate, and a 2-state screening rule (`pass` vs `screen_out` against the candidate's fixed raw form cells). Total explored state space at the sync commit: 376 distinct states.
- **Atomicity assumption:** Every write command executes inside `VacancyWrite.ExecuteLockedAsync` (`SELECT * FROM vacancy WHERE id = {id} FOR UPDATE`). If a new write handler bypasses `VacancyWrite.ExecuteLockedAsync`, inter-request races are NOT modeled here and must be checked separately.
- **Out of scope:** Multi-candidate duplicate/resubmission merging (`FormImportPlan`), CSV parsing, Header Drift confirmation, candidate typed-detail provenance, email template rendering, and client UI locking.

## How to run the check

1. First inspect any diff since the sync commit using the `git diff` command above. If any covered handler, domain rule, or read projection changed, update the matching action or projection in `VacancyLifecycle.tla` **to reflect the new code faithfully** (never weaken an invariant to make it pass).
2. Run the pstack `/statechart` skill against `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla` using config `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.cfg` and view `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.view.mjs`, writing output to a fresh scratch directory outside the repository (for example `/tmp/verify-vacancy-lifecycle-<run>`).
3. Read the `/statechart` report and Mermaid statechart:
   - Check which invariants pass and which fail.
   - Compare any failing invariants against the **Known baseline findings** below.
   - Any newly failing invariant or shorter/new bug path is a regression or a modeling drift.

## Known baseline findings (at sync commit `216de4571106ba43fc9f04ac70eeabd1d710e649`)

Two invariants **fail on the current codebase**. Both counterexamples were replayed step-for-step against the real C# command handlers (`UpdateCandidateReviewCommandHandler`, `UpdateCandidateOutcomeCommandHandler`, `UpsertScreeningRulesCommandHandler`), `VacancyProgress`, and `CandidateListReader` and confirmed to reproduce in production code. Do not weaken these invariants; keep them failing until the product bugs are fixed.

### 1. `OutcomeRequiresShortlisted` breaks (3 steps)

- **Code cause:** `Candidate.ApplyReview` (`src/hr-sat.Domain/Domain/Candidates/Candidate.cs:217`) checks `if (HireOutcome is CandidateHireOutcome.Hired or CandidateHireOutcome.Runaway)` and omits `CandidateHireOutcome.Declined`.
- **Counterexample:**
  1. Start with a candidate in open Round 1 (`reviewStatus = new`, `hireOutcome = none`).
  2. HR shortlists the candidate (`UpdateCandidateReviewCommand(..., "shortlisted", null)`).
  3. HR marks the candidate `declined` (`UpdateCandidateOutcomeCommand(..., "declined", null)`).
  4. HR changes review status to `flagged` or `rejected` (`UpdateCandidateReviewCommand(..., "flagged", null)`). The call succeeds, leaving `reviewStatus = flagged`, `hireOutcome = declined`. `CandidateListReader` then reports `Counts.Declined = 0` because it filters `ReviewStatus == Shortlisted && HireOutcome == Declined`, and `contactability()` treats `(rejected, declined)` as contactable.

### 2. `ActiveHiresConsistentWithVisibleList` breaks (3 steps)

- **Code cause:** `UpsertScreeningRulesCommandHandler` -> `ActiveRoundScreeningRefresher.RefreshAsync` updates `ScreenedOut = true` on active-round form candidates even when `HireOutcome == Hired` (and `Candidate.ApplyReview` / `Candidate.SetHireOutcome` do not forbid reviewing/hiring a screened-out candidate), while `VacancyProgress.cs:37,72` counts `c.HireOutcome == CandidateHireOutcome.Hired` without `!c.ScreenedOut` whereas `CandidateListReader.cs:38-41` requires `!c.ScreenedOut`.
- **Counterexample:**
  1. Start with a passing form candidate in open Round 1 (`screenedOut = false`, `reviewStatus = new`, `hireOutcome = none`).
  2. HR shortlists the candidate (`UpdateCandidateReviewCommand(..., "shortlisted", null)`).
  3. HR marks the candidate `hired` (`UpdateCandidateOutcomeCommand(..., "hired", null)`).
  4. HR saves a screening rule matching the candidate's form answer (`UpsertScreeningRulesCommand`). `ActiveRoundScreeningRefresher` sets `screenedOut = true`. `VacancyProgress.GetDetailsAsync` now reports `Progress.TotalCandidates = 0` and `Hiring.ActiveHires = 1` (can show `Filled`), while `CandidateListReader` reports `Counts.Hired = 0` and `Counts.ScreenedOut = 1`.

## Telling a real bug from a modeling error

Whenever `/statechart` reports a new invariant failure:

1. Read the numbered shortest path in the `/statechart` report.
2. Replay that exact sequence of commands step-by-step in a focused xUnit test using `TestDbContext` (`dotnet test tests/hr-sat.Tests/hr-sat.Tests.csproj --filter ...`) against the real handlers (`UpdateCandidateReviewCommandHandler`, `UpdateCandidateOutcomeCommandHandler`, `CloseIntakeRoundCommandHandler`, `CreateIntakeRoundCommandHandler`, `PromoteCandidatesCommandHandler`, `UpsertScreeningRulesCommandHandler`, `CloseVacancyCommandHandler`, `ReopenVacancyCommandHandler`, `DeleteCandidateCommandHandler`, `VacancyProgress`, `CandidateListReader`).
3. **If the real code reproduces the failure:** it is a **real bug**. Report the counterexample in the code's terms and fix the code (or keep it reported as an open finding if you were not asked to fix it).
4. **If the real code rejects one of the steps:** the TLA+ model omitted a guard that the real code enforces. Tighten the TLA+ action guard to match the exact C# guard, add the file:line comment in `VacancyLifecycle.tla`, and re-run `/statechart`.

## Updating the verification after an intended change

1. Edit `VacancyLifecycle.tla` so every modified handler's guard and state update matches the C# code line-for-line.
2. If you fixed one of the known baseline findings above, remove it from **Known baseline findings** once `/statechart` confirms the invariant passes, and verify the invariant still fails on a scratch revert of your fix.
3. Confirm all remaining invariants pass with `/statechart`.
4. Only after confirming the model accurately describes every file in the coverage list at the new commit, update **Sync commit** in this `SKILL.md` and in the header comment of `VacancyLifecycle.tla`.
