using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;

namespace Herring.Application.Features.Candidates.UpdateReview;

public sealed record UpdateCandidateReviewCommand(
    long VacancyId,
    long RoundId,
    long CandidateId,
    string? ReviewStatus,
    string? Notes) : ICommand<CandidateDetailsResponse>;
