---- MODULE VacancyLifecycle ----
EXTENDS Naturals, FiniteSets

(*
 * Faithful state-machine model of the Vacancy, IntakeRound, and Candidate
 * lifecycle in hr-sat.
 *
 * Every vacancy write executes inside a PostgreSQL row lock
 * (`SELECT * FROM vacancy WHERE id = {id} FOR UPDATE` via
 * `AppDbContext.FindVacancyForUpdateAsync` and `VacancyWrite.ExecuteLockedAsync`),
 * so each command handler runs as one indivisible step with respect to all
 * other writes on the same vacancy.
 *
 * Sync commit: 216de4571106ba43fc9f04ac70eeabd1d710e649
 *)

CONSTANT MaxRounds

ASSUME MaxRounds \in Nat /\ MaxRounds >= 2

VARIABLES
    vacancyStatus,             \* "open" | "closed"
    screeningRule,             \* "pass" | "screen_out" (vacancy ScreeningRuleSet on candidate's fixed raw cells)
    roundState,                \* [1..MaxRounds -> {"absent", "open", "closed"}]
    candRound,                 \* 0 (not present / deleted) or r \in 1..MaxRounds
    reviewStatus,              \* "new" | "flagged" | "shortlisted" | "rejected"
    hireOutcome,               \* "none" | "hired" | "runaway" | "declined"
    screenedOut,               \* BOOLEAN (materialized candidate.screened_out)
    closedRoundReopened,       \* ghost flag: TRUE iff a closed round became non-closed
    mutatedWhileVacancyClosed, \* ghost flag: TRUE iff state changed while vacancyStatus = "closed"
    mutatedSettledRoundReview, \* ghost flag: TRUE iff a closed round's review/screening/presence mutated illegally
    invalidPromotion,          \* ghost flag: TRUE iff promotion violated source/target/eligibility/verdict rules
    deletedScreenedOut         \* ghost flag: TRUE iff a screened-out form candidate was deleted

vars == <<
    vacancyStatus,
    screeningRule,
    roundState,
    candRound,
    reviewStatus,
    hireOutcome,
    screenedOut,
    closedRoundReopened,
    mutatedWhileVacancyClosed,
    mutatedSettledRoundReview,
    invalidPromotion,
    deletedScreenedOut
>>

Rounds == 1..MaxRounds

OpenRounds == {r \in Rounds : roundState[r] = "open"}

ActiveRound ==
    IF OpenRounds = {} THEN 0
    ELSE CHOOSE r \in OpenRounds : TRUE

AbsentRounds == {r \in Rounds : roundState[r] = "absent"}

NextRoundNumber ==
    CHOOSE r \in AbsentRounds : \A s \in AbsentRounds : r <= s

\* Evaluated on every step so guard regressions on closed vacancies, settled
\* rounds, or round reopening violate invariants without multiplying clean states.
TrackSafetyFlags ==
    /\ closedRoundReopened' = (
        closedRoundReopened \/
        \E r \in Rounds : roundState[r] = "closed" /\ roundState'[r] /= "closed"
       )
    /\ mutatedWhileVacancyClosed' = (
        mutatedWhileVacancyClosed \/
        (vacancyStatus = "closed" /\
         <<roundState', screeningRule', candRound', reviewStatus', hireOutcome', screenedOut'>> /=
         <<roundState, screeningRule, candRound, reviewStatus, hireOutcome, screenedOut>>)
       )
    /\ mutatedSettledRoundReview' = (
        mutatedSettledRoundReview \/
        (candRound \in Rounds /\ roundState[candRound] = "closed" /\
         candRound' = candRound /\
         (reviewStatus' /= reviewStatus \/ screenedOut' /= screenedOut)) \/
        (candRound \in Rounds /\ roundState[candRound] = "closed" /\
         candRound' = 0) \/
        (candRound' \in Rounds /\ roundState[candRound'] = "closed" /\
         candRound' /= candRound)
       )

\* Initial state after Vacancy.Create + one Form candidate imported into Round 1
\* (`Vacancy.cs:67`, `IntakeRound.cs:29`, `FormImportPipeline.cs:204`).
Init ==
    /\ vacancyStatus = "open"
    /\ screeningRule = "pass"
    /\ roundState = [r \in Rounds |-> IF r = 1 THEN "open" ELSE "absent"]
    /\ candRound = 1
    /\ reviewStatus = "new"
    /\ hireOutcome = "none"
    /\ screenedOut = FALSE
    /\ closedRoundReopened = FALSE
    /\ mutatedWhileVacancyClosed = FALSE
    /\ mutatedSettledRoundReview = FALSE
    /\ invalidPromotion = FALSE
    /\ deletedScreenedOut = FALSE

\* Vacancy.Close (`Vacancy.cs:206`, `VacancyLifecycleRules.cs:8`).
\* Leaves any open round open; reopening the vacancy resumes it.
CloseVacancy ==
    /\ vacancyStatus = "open"
    /\ vacancyStatus' = "closed"
    /\ UNCHANGED <<screeningRule, roundState, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* Vacancy.Reopen (`Vacancy.cs:219`, `VacancyLifecycleRules.cs:17`).
ReopenVacancy ==
    /\ vacancyStatus = "closed"
    /\ vacancyStatus' = "open"
    /\ UNCHANGED <<screeningRule, roundState, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* Vacancy.CloseRound (`Vacancy.cs:54`, `VacancyRoundRules.cs:23`, `IntakeRound.cs:45`).
CloseRound(r) ==
    /\ vacancyStatus = "open"
    /\ roundState[r] = "open"
    /\ roundState' = [roundState EXCEPT ![r] = "closed"]
    /\ UNCHANGED <<vacancyStatus, screeningRule, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* Vacancy.CreateRound (`Vacancy.cs:37`, `VacancyRoundRules.cs:8,56`).
CreateRound ==
    /\ vacancyStatus = "open"
    /\ ActiveRound = 0
    /\ AbsentRounds /= {}
    /\ roundState' = [roundState EXCEPT ![NextRoundNumber] = "open"]
    /\ UNCHANGED <<vacancyStatus, screeningRule, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* UpsertScreeningRulesCommandHandler + ActiveRoundScreeningRefresher.RefreshAsync
\* (`Vacancy.cs:145`, `UpsertScreeningRulesCommandHandler.cs:20`, `ActiveRoundScreeningRefresher.cs:12`).
UpsertScreeningRules(newRule) ==
    /\ vacancyStatus = "open"
    /\ newRule \in {"pass", "screen_out"}
    /\ newRule /= screeningRule
    /\ screeningRule' = newRule
    /\ screenedOut' =
        IF candRound /= 0 /\ roundState[candRound] = "open"
        THEN (newRule = "screen_out")
        ELSE screenedOut
    /\ UNCHANGED <<vacancyStatus, roundState, candRound, reviewStatus, hireOutcome,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* Vacancy.ReviewCandidate -> Candidate.ApplyReview (`Vacancy.cs:367`, `Candidate.cs:215`,
\* `CandidateReviewTransitions.cs:7`).
\* Faithful to current code: `Candidate.cs:217` blocks only `Hired` and `Runaway`, not `Declined`.
ReviewCandidate(newStatus) ==
    /\ vacancyStatus = "open"
    /\ candRound /= 0
    /\ roundState[candRound] = "open"
    /\ newStatus \in {"shortlisted", "flagged", "rejected"}
    /\ newStatus /= reviewStatus
    /\ hireOutcome \notin {"hired", "runaway"}
    /\ reviewStatus' = newStatus
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, candRound, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* Vacancy.SetCandidateHireOutcome -> Candidate.SetHireOutcome
\* (`Vacancy.cs:387,329`, `Candidate.cs:243`, `CandidateHireOutcomeTransitions.cs:7`).
\* Allowed on both open and closed rounds while the vacancy is open (ADR-0010 amendment).
SetHireOutcome(newOutcome) ==
    /\ vacancyStatus = "open"
    /\ candRound /= 0
    /\ newOutcome \in {"none", "hired", "runaway", "declined"}
    /\ newOutcome /= hireOutcome
    /\ (newOutcome /= "none") => (reviewStatus = "shortlisted")
    /\ \/ newOutcome = "none"
       \/ (newOutcome = "hired" /\ hireOutcome \in {"none", "declined", "runaway"})
       \/ (newOutcome = "runaway" /\ hireOutcome = "hired")
       \/ (newOutcome = "declined" /\ hireOutcome = "none")
    /\ hireOutcome' = newOutcome
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, candRound, reviewStatus, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

\* PromoteCandidatesCommandHandler -> Vacancy.PromoteCandidates -> Candidate.PromoteTo
\* (`PromoteCandidatesCommandHandler.cs:23`, `Vacancy.cs:399`, `VacancyPromotionRules.cs:9`,
\* `CandidatePromotionRules.cs:7`, `Candidate.cs:272`).
PromoteCandidate ==
    /\ vacancyStatus = "open"
    /\ candRound /= 0
    /\ roundState[candRound] = "closed"
    /\ ActiveRound /= 0
    /\ reviewStatus \in {"new", "flagged", "shortlisted"}
    /\ hireOutcome = "none"
    /\ candRound' = ActiveRound
    /\ screenedOut' = (screeningRule = "screen_out")
    /\ invalidPromotion' = (
        invalidPromotion \/
        ~(vacancyStatus = "open" /\
          roundState[candRound] = "closed" /\
          roundState[candRound'] = "open" /\
          reviewStatus \in {"new", "flagged", "shortlisted"} /\
          hireOutcome = "none" /\
          screenedOut' = (screeningRule = "screen_out"))
       )
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, reviewStatus, hireOutcome,
                   deletedScreenedOut>>
    /\ TrackSafetyFlags

\* DeleteCandidateCommandHandler -> Vacancy.EnsureCanRemoveCandidate
\* (`DeleteCandidateCommandHandler.cs:19`, `Vacancy.cs:295-318`).
DeleteCandidate ==
    /\ vacancyStatus = "open"
    /\ candRound /= 0
    /\ roundState[candRound] = "open"
    /\ ~screenedOut
    /\ deletedScreenedOut' = (deletedScreenedOut \/ screenedOut)
    /\ candRound' = 0
    /\ reviewStatus' = "new"
    /\ hireOutcome' = "none"
    /\ screenedOut' = FALSE
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, invalidPromotion>>
    /\ TrackSafetyFlags

\* ImportFormCommandHandler -> FormImportPipeline.AddNewCandidate
\* (`ImportFormCommandHandler.cs:39`, `FormImportPipeline.cs:204`, `Vacancy.cs:260,281`).
ImportFormCandidate ==
    /\ vacancyStatus = "open"
    /\ ActiveRound /= 0
    /\ candRound = 0
    /\ candRound' = ActiveRound
    /\ reviewStatus' = "new"
    /\ hireOutcome' = "none"
    /\ screenedOut' = (screeningRule = "screen_out")
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

Next ==
    \/ CloseVacancy
    \/ ReopenVacancy
    \/ \E r \in Rounds : CloseRound(r)
    \/ CreateRound
    \/ \E rule \in {"pass", "screen_out"} : UpsertScreeningRules(rule)
    \/ \E s \in {"shortlisted", "flagged", "rejected"} : ReviewCandidate(s)
    \/ \E o \in {"none", "hired", "runaway", "declined"} : SetHireOutcome(o)
    \/ PromoteCandidate
    \/ DeleteCandidate
    \/ ImportFormCandidate

Spec == Init /\ [][Next]_vars

(* ---------- Read-model projections (mirroring C# queries verbatim) ---------- *)

\* `VacancyProgress.cs:37,72`: counts `c.HireOutcome == Hired` without `!c.ScreenedOut`.
VacancyProgressActiveHires ==
    IF candRound /= 0 /\ hireOutcome = "hired" THEN 1 ELSE 0

\* `CandidateListReader.cs:38-41`: counts `!c.ScreenedOut && Shortlisted && Hired`.
CandidateListVisibleHired ==
    IF candRound /= 0 /\ ~screenedOut /\ reviewStatus = "shortlisted" /\ hireOutcome = "hired"
    THEN 1 ELSE 0

(* ---------- Domain invariants ---------- *)

TypeOK ==
    /\ vacancyStatus \in {"open", "closed"}
    /\ screeningRule \in {"pass", "screen_out"}
    /\ roundState \in [Rounds -> {"absent", "open", "closed"}]
    /\ candRound \in ({0} \cup Rounds)
    /\ reviewStatus \in {"new", "flagged", "shortlisted", "rejected"}
    /\ hireOutcome \in {"none", "hired", "runaway", "declined"}
    /\ screenedOut \in BOOLEAN

AtMostOneActiveRound ==
    Cardinality(OpenRounds) <= 1

ClosedRoundNeverReopens ==
    ~closedRoundReopened

SettledRoundReviewDataImmutable ==
    ~mutatedSettledRoundReview

ClosedVacancyFrozen ==
    ~mutatedWhileVacancyClosed

PromotionEligibilityAndTarget ==
    ~invalidPromotion

ScreenedOutCandidateNeverDeleted ==
    ~deletedScreenedOut

\* CONTEXT.md: "Hire Outcome: Set only on shortlisted candidates".
\* CandidateListReader.cs and contactability() assume hireOutcome /= none => shortlisted.
OutcomeRequiresShortlisted ==
    (candRound /= 0 /\ hireOutcome /= "none") => reviewStatus = "shortlisted"

\* CONTEXT.md + ADR-0014: VacancyProgress.ActiveHires and CandidateListReader.Counts.Hired must agree.
ActiveHiresConsistentWithVisibleList ==
    VacancyProgressActiveHires = CandidateListVisibleHired

====
