using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;

namespace Herring.Application.Features.Candidates.PromoteCandidates;

public sealed record PromoteCandidatesCommand(
    long VacancyId,
    long RoundId,
    long SourceRoundId,
    IReadOnlyList<long>? CandidateIds)
    : ICommand<IReadOnlyList<CandidateSummaryResponse>>;