using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;

namespace Herring.Application.Features.Candidates.UpdateDetails;

public sealed record UpdateCandidateDetailsCommand(
    long VacancyId,
    long RoundId,
    long CandidateId,
    string? FullName,
    string? ContactEmail,
    string? ContactPhone = null) : ICommand<CandidateDetailsResponse>;
