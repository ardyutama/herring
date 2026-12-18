export const title = "Vacancy, Intake Round, and Candidate Lifecycle";

export const colors = {
  Active: "teal",
  Settled: "blue",
  Broken: "pink",
};

const isOutcomeBug = (v) =>
  v.candRound !== 0 &&
  v.hireOutcome !== "none" &&
  v.reviewStatus !== "shortlisted";

const isHiredScreenedBug = (v) =>
  v.candRound !== 0 && v.hireOutcome === "hired" && v.screenedOut;

export const state = (v) => {
  if (v.closedRoundReopened) return "Closed round reopened";
  if (v.mutatedWhileVacancyClosed) return "Mutated while vacancy closed";
  if (v.mutatedSettledRoundReview) return "Settled round review mutated";
  if (v.invalidPromotion) return "Invalid promotion";
  if (v.deletedScreenedOut) return "Screened-out candidate deleted";
  if (isOutcomeBug(v) && isHiredScreenedBug(v)) {
    return "Non-shortlisted and screened-out hire";
  }
  if (isOutcomeBug(v)) return "Non-shortlisted with Declined outcome";
  if (isHiredScreenedBug(v)) return "Hired candidate screened out";

  if (v.candRound === 0) return "Active: Unshortlisted";

  if (v.roundState[v.candRound] === "closed") {
    return "Settled round";
  }

  if (v.hireOutcome === "hired") return "Active: Hired";
  if (v.hireOutcome === "declined") return "Active: Declined";
  if (v.reviewStatus === "shortlisted") return "Active: Shortlisted";
  return "Active: Unshortlisted";
};

export const group = (v) => {
  if (
    v.closedRoundReopened ||
    v.mutatedWhileVacancyClosed ||
    v.mutatedSettledRoundReview ||
    v.invalidPromotion ||
    v.deletedScreenedOut ||
    isOutcomeBug(v) ||
    isHiredScreenedBug(v)
  ) {
    return "Broken";
  }
  if (v.candRound !== 0 && v.roundState[v.candRound] === "closed") return "Settled";
  return "Active";
};

export const step = (action, from, to) => {
  switch (action) {
    case "CloseVacancy":
      return "HR closes vacancy";
    case "ReopenVacancy":
      return "HR reopens vacancy";
    case "CloseRound":
      return "HR closes round";
    case "CreateRound":
      return "HR opens next round";
    case "UpsertScreeningRules":
      return to.screeningRule === "screen_out"
        ? "HR tightens screening rule"
        : "HR relaxes screening rule";
    case "ReviewCandidate":
      return to.reviewStatus === "shortlisted"
        ? "HR shortlists"
        : "HR marks flagged or rejected";
    case "SetHireOutcome":
      if (to.hireOutcome === "hired") return "HR marks hired";
      if (to.hireOutcome === "declined") return "HR marks declined";
      if (to.hireOutcome === "runaway") return "HR marks runaway";
      return "HR clears outcome";
    case "PromoteCandidate":
      return "HR promotes to active round";
    case "DeleteCandidate":
      return "HR removes candidate";
    case "ImportFormCandidate":
      return "HR imports form candidate";
    default:
      return action;
  }
};
