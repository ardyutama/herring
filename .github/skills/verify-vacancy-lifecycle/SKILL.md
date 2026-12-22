---
name: verify-vacancy-lifecycle
description: "Formally model-check the Herring Vacancy, IntakeRound, and Candidate lifecycle state machine (settled rounds, closed vacancies, hire outcomes, screening verdicts, candidate deletion, and promotion) with TLA+ and /statechart. Use before or after changing Vacancy, IntakeRound, Candidate, promotion, screening refresh, VacancyProgress, or CandidateListReader lifecycle rules."
---

# Verify Vacancy, Intake Round, and Candidate Lifecycle

This skill formally checks the cross-operation lifecycle invariants of `Herring` using TLA+ (`VacancyLifecycle.tla`) and the pstack `/statechart` skill. Unit tests check individual transitions; this check exhaustively explores every reachable sequence of vacancy, round, review, hire-outcome, screening-rule, deletion, import, and promotion commands within its bound.

## Sync commit and covered code

- **Sync commit:** `5a008bed95d5538a80bd308afd41ba1aa4d43b55`
- **Model files (in this skill directory):**
  - `VacancyLifecycle.tla` is the comment-free TLA+ specification mirroring each command handler's exact guards and mutations.
  - `VacancyLifecycle.cfg` is the TLC configuration (`MaxRounds = 2`, 9 invariants).
  - `VacancyLifecycle.view.mjs` is the plain-English statechart view for `/statechart`.

### Covered source files and functions

Check whether a change touches the verified model by running:

```sh
git diff 5a008bed95d5538a80bd308afd41ba1aa4d43b55..HEAD -- \
  src/Herring.Domain/Domain/Vacancies/Vacancy.cs \
  src/Herring.Domain/Domain/Vacancies/VacancyLifecycleRules.cs \
  src/Herring.Domain/Domain/Vacancies/VacancyRoundRules.cs \
  src/Herring.Domain/Domain/Vacancies/VacancyPromotionRules.cs \
  src/Herring.Domain/Domain/IntakeRounds/IntakeRound.cs \
  src/Herring.Domain/Domain/Candidates/Candidate.cs \
  src/Herring.Domain/Domain/Candidates/CandidateReviewTransitions.cs \
  src/Herring.Domain/Domain/Candidates/CandidateHireOutcomeTransitions.cs \
  src/Herring.Domain/Domain/Candidates/CandidatePromotionRules.cs \
  src/Herring.Application/Features/Shared/VacancyWrite.cs \
  src/Herring.Application/Features/Shared/RoundWrite.cs \
  src/Herring.Application/Features/Shared/ActiveRoundScreeningRefresher.cs \
  src/Herring.Application/Features/ScreeningRules/Upsert/UpsertScreeningRulesCommandHandler.cs \
  src/Herring.Application/Features/ScreeningRules/Preview/PreviewScreeningRulesQueryHandler.cs \
  src/Herring.Application/Features/Candidates/PromoteCandidates/PromoteCandidatesCommandHandler.cs \
  src/Herring.Application/Features/Candidates/Delete/DeleteCandidateCommandHandler.cs \
  src/Herring.Application/Features/Vacancies/VacancyProgress.cs \
  src/Herring.Application/Features/Candidates/Shared/CandidateListReader.cs \
  src/Herring.Client/src/features/candidates/format.ts
```

Specific functions mapped 1-to-1 in `VacancyLifecycle.tla`:

| TLA+ Action / Projection | Covered Code |
| --- | --- |
| Atomicity (one step per command) | `VacancyWrite.ExecuteLockedAsync`, `AppDbContext.FindVacancyForUpdateAsync` (`SELECT ... FOR UPDATE`) |
| `CloseVacancy`, `ReopenVacancy` | `Vacancy.Close`, `Vacancy.Reopen`, `VacancyLifecycleRules.Close`, `VacancyLifecycleRules.Reopen` |
| `CloseRound`, `CreateRound` | `Vacancy.CloseRound`, `Vacancy.CreateRound`, `VacancyRoundRules.*`, `IntakeRound.Close` |
| `UpsertScreeningRules` | `UpsertScreeningRulesCommandHandler.Handle`, `Vacancy.UpsertScreeningRules`, `ActiveRoundScreeningRefresher.RefreshAsync`, `PreviewScreeningRulesQueryHandler.Handle` |
| `ReviewCandidate` | `UpdateCandidateReviewCommandHandler.Handle`, `Vacancy.ReviewCandidate`, `Candidate.ApplyReview`, `CandidateReviewTransitions.Validate` |
| `SetHireOutcome` | `UpdateCandidateOutcomeCommandHandler.Handle`, `Vacancy.SetCandidateHireOutcome`, `Vacancy.EnsureCanRecordHireOutcome`, `Candidate.SetHireOutcome`, `CandidateHireOutcomeTransitions.Calculate` |
| `PromoteCandidate` | `PromoteCandidatesCommandHandler.Handle`, `Vacancy.PromoteCandidates`, `VacancyPromotionRules.ValidatePromotion`, `CandidatePromotionRules.CanBePromoted`, `Candidate.PromoteTo` |
| `DeleteCandidate` | `DeleteCandidateCommandHandler.Handle`, `Vacancy.EnsureCanRemoveCandidate` |
| `ImportFormCandidate` | `ImportFormCommandHandler.Handle`, `FormImportPipeline.AddNewCandidate`, `Vacancy.EnsureCanReceiveCandidateImport` |
| `VacancyProgressActiveHires` | `VacancyProgress.GetSummariesAsync`, `VacancyProgress.GetDetailsAsync` |
| `CandidateListVisibleHired` | `CandidateListReader.ReadAsync` (plus `contactability()` in `src/Herring.Client/src/features/candidates/format.ts`) |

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

- **Bounds:** 1 vacancy, `MaxRounds = 2` intake rounds (covers round closure, gap between rounds with no active round, opening a new round, and promotion across rounds), 1 form-sourced candidate, and a 2-state screening rule (`pass` vs `screen_out` against the candidate's fixed raw form cells). Total explored state space: 260 distinct states and 660 steps.
- **Atomicity assumption:** Every write command executes inside `VacancyWrite.ExecuteLockedAsync` (`SELECT * FROM vacancy WHERE id = {id} FOR UPDATE`). If a new write handler bypasses `VacancyWrite.ExecuteLockedAsync`, inter-request races are NOT modeled here and must be checked separately.
- **Out of scope:** Multi-candidate duplicate/resubmission merging (`FormImportPlan`), CSV parsing, Header Drift confirmation, candidate typed-detail provenance, email template rendering, and client UI locking.

## How to run the check

1. First inspect any diff since the sync commit using the `git diff` command above. If any covered handler, domain rule, or read projection changed, update the matching action or projection in `VacancyLifecycle.tla` **to reflect the new code faithfully** (never weaken an invariant to make it pass).
2. Run the pstack `/statechart` skill against `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.tla` using config `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.cfg` and view `.github/skills/verify-vacancy-lifecycle/VacancyLifecycle.view.mjs`, writing output to a fresh scratch directory outside the repository (for example `/tmp/verify-vacancy-lifecycle-<run>`).
3. Read the `/statechart` report and Mermaid statechart:
   - Check which invariants pass and which fail.
   - Compare any failing invariants against **Known baseline findings** below.
   - Any failing invariant is a regression or a modeling drift.

## Known baseline findings

None. All 9 invariants (`TypeOK`, `AtMostOneActiveRound`, `ClosedRoundNeverReopens`, `SettledRoundReviewDataImmutable`, `ClosedVacancyFrozen`, `PromotionEligibilityAndTarget`, `ScreenedOutCandidateNeverDeleted`, `OutcomeRequiresShortlisted`, and `ActiveHiresConsistentWithVisibleList`) plus `NoDeadlock` hold across all 260 reachable states (660 steps).

## Telling a real bug from a modeling error

Whenever `/statechart` reports a new invariant failure:

1. Read the numbered shortest path in the `/statechart` report.
2. Replay that exact sequence of commands step-by-step in a focused xUnit test using `TestDbContext` (`dotnet test tests/Herring.Tests/Herring.Tests.csproj --filter ...`) against the real handlers (`UpdateCandidateReviewCommandHandler`, `UpdateCandidateOutcomeCommandHandler`, `CloseIntakeRoundCommandHandler`, `CreateIntakeRoundCommandHandler`, `PromoteCandidatesCommandHandler`, `UpsertScreeningRulesCommandHandler`, `CloseVacancyCommandHandler`, `ReopenVacancyCommandHandler`, `DeleteCandidateCommandHandler`, `VacancyProgress`, `CandidateListReader`).
3. **If the real code reproduces the failure:** it is a **real bug**. Report the counterexample in the code's terms and fix the code (or keep it reported as an open finding if you were not asked to fix it).
4. **If the real code rejects one of the steps:** the TLA+ model omitted a guard that the real code enforces. Tighten the TLA+ action guard to match the exact C# guard, update the covered-code table in this `SKILL.md` if needed, and re-run `/statechart`.

## Updating the verification after an intended change

1. Edit `VacancyLifecycle.tla` so every modified handler's guard and state update matches the C# code line-for-line. Keep `VacancyLifecycle.tla` comment-free.
2. Confirm all 9 invariants pass with `/statechart` and update the explored state count in **Scope, bounds, and assumptions** and **Known baseline findings** to match TLC's output.
3. Only after confirming the model accurately describes every file in the coverage list at the new commit, update **Sync commit** and the `git diff` base in this `SKILL.md`. This `SKILL.md` owns the sync commit; do not add a sync-commit header comment to `VacancyLifecycle.tla`.
