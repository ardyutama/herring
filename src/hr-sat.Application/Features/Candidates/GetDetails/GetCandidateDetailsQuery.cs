using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.Candidates.GetDetails;

public sealed record GetCandidateDetailsQuery(long VacancyId, long RoundId, long CandidateId)
    : IQuery<CandidateDetailsResponse>;