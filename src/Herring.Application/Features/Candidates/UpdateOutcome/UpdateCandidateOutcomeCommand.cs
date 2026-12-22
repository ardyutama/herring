using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;

namespace Herring.Application.Features.Candidates.UpdateOutcome;

public sealed record UpdateCandidateOutcomeCommand(
    long VacancyId,
    long RoundId,
    long CandidateId,
    string? Outcome,
    string? Note) : ICommand<CandidateDetailsResponse>;