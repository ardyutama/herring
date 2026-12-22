using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;

namespace Herring.Application.Features.Candidates.MessagingSummary;

public sealed record GetMessagingSummaryQuery(long VacancyId, long RoundId)
    : IQuery<IReadOnlyList<CandidateSummaryResponse>>;
