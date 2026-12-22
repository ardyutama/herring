using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;

namespace Herring.Application.Features.Candidates.UpdateRequirementReview;

public sealed record UpdateCandidateRequirementReviewCommand(
    long VacancyId,
    long RoundId,
    long CandidateId,
    long RequirementId,
    bool Confirmed) : ICommand<CandidateDetailsResponse>;
