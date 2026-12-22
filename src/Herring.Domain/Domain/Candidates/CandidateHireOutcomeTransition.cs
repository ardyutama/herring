namespace Herring.Domain.Candidates;

internal sealed record CandidateHireOutcomeTransition(
    CandidateHireOutcome Outcome,
    string? Notes);