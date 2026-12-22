---- MODULE VacancyLifecycle ----
EXTENDS Naturals, FiniteSets

CONSTANT MaxRounds

ASSUME MaxRounds \in Nat /\ MaxRounds >= 2

VARIABLES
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

CloseVacancy ==
    /\ vacancyStatus = "open"
    /\ vacancyStatus' = "closed"
    /\ UNCHANGED <<screeningRule, roundState, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

ReopenVacancy ==
    /\ vacancyStatus = "closed"
    /\ vacancyStatus' = "open"
    /\ UNCHANGED <<screeningRule, roundState, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

CloseRound(r) ==
    /\ vacancyStatus = "open"
    /\ roundState[r] = "open"
    /\ roundState' = [roundState EXCEPT ![r] = "closed"]
    /\ UNCHANGED <<vacancyStatus, screeningRule, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

CreateRound ==
    /\ vacancyStatus = "open"
    /\ ActiveRound = 0
    /\ AbsentRounds /= {}
    /\ roundState' = [roundState EXCEPT ![NextRoundNumber] = "open"]
    /\ UNCHANGED <<vacancyStatus, screeningRule, candRound, reviewStatus, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

UpsertScreeningRules(newRule) ==
    /\ vacancyStatus = "open"
    /\ newRule \in {"pass", "screen_out"}
    /\ newRule /= screeningRule
    /\ screeningRule' = newRule
    /\ screenedOut' =
        IF candRound /= 0 /\ roundState[candRound] = "open" /\ hireOutcome = "none"
        THEN (newRule = "screen_out")
        ELSE screenedOut
    /\ UNCHANGED <<vacancyStatus, roundState, candRound, reviewStatus, hireOutcome,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

ReviewCandidate(newStatus) ==
    /\ vacancyStatus = "open"
    /\ candRound /= 0
    /\ roundState[candRound] = "open"
    /\ newStatus \in {"shortlisted", "flagged", "rejected"}
    /\ newStatus /= reviewStatus
    /\ hireOutcome = "none"
    /\ reviewStatus' = newStatus
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, candRound, hireOutcome, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

SetHireOutcome(newOutcome) ==
    /\ vacancyStatus = "open"
    /\ candRound /= 0
    /\ newOutcome \in {"none", "hired", "runaway", "declined"}
    /\ newOutcome /= hireOutcome
    /\ (newOutcome /= "none") => (reviewStatus = "shortlisted" /\ ~screenedOut)
    /\ \/ newOutcome = "none"
       \/ (newOutcome = "hired" /\ hireOutcome \in {"none", "declined", "runaway"})
       \/ (newOutcome = "runaway" /\ hireOutcome = "hired")
       \/ (newOutcome = "declined" /\ hireOutcome = "none")
    /\ hireOutcome' = newOutcome
    /\ UNCHANGED <<vacancyStatus, screeningRule, roundState, candRound, reviewStatus, screenedOut,
                   invalidPromotion, deletedScreenedOut>>
    /\ TrackSafetyFlags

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

VacancyProgressActiveHires ==
    IF candRound /= 0 /\ hireOutcome = "hired" THEN 1 ELSE 0

CandidateListVisibleHired ==
    IF candRound /= 0 /\ ~screenedOut /\ reviewStatus = "shortlisted" /\ hireOutcome = "hired"
    THEN 1 ELSE 0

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

OutcomeRequiresShortlisted ==
    (candRound /= 0 /\ hireOutcome /= "none") => reviewStatus = "shortlisted"

ActiveHiresConsistentWithVisibleList ==
    VacancyProgressActiveHires = CandidateListVisibleHired

====
