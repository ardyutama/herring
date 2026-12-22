using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;

namespace Herring.Application.Features.Candidates.PromoteSummary;

public sealed record GetPromoteSummaryQuery(long VacancyId, long SourceRoundId)
    : IQuery<IReadOnlyList<CandidateSummaryResponse>>;