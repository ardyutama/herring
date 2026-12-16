using hr_sat.Application.Abstractions.Data;
using hr_sat.Application.Abstractions.Messaging;
using hr_sat.Application.Features.Candidates.List;
using hr_sat.Application.Features.Candidates.Shared;
using hr_sat.Domain;
using hr_sat.Domain.IntakeRounds;
using hr_sat.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace hr_sat.Application.Features.Candidates.ReviewQueue;

internal sealed class GetReviewQueueQueryHandler(
    IApplicationDbContext dbContext,
    ICandidateListReader candidateListReader)
    : IQueryHandler<GetReviewQueueQuery, IReadOnlyList<CandidateSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<CandidateSummaryResponse>>> Handle(
        GetReviewQueueQuery query,
        CancellationToken cancellationToken)
    {
        var vacancyExists = await dbContext.Vacancies
            .AsNoTracking()
            .AnyAsync(vacancy => vacancy.Id == query.VacancyId, cancellationToken);
        if (!vacancyExists)
        {
            return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                VacancyErrors.NotFound(query.VacancyId));
        }

        var roundExists = await dbContext.IntakeRounds
            .AsNoTracking()
            .AnyAsync(
                item => item.Id == query.RoundId && item.VacancyId == query.VacancyId,
                cancellationToken);
        if (!roundExists)
        {
            return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                IntakeRoundErrors.NotFound(query.RoundId));
        }

        var includeScreenedOut = string.Equals(
            query.Screened,
            "all",
            StringComparison.OrdinalIgnoreCase);
        var readResult = await candidateListReader.ReadAsync(
            new CandidateListReadRequest(
                query.RoundId,
                query.Status,
                query.Outcome,
                query.Query,
                query.Sort,
                includeScreenedOut,
                Page: 1,
                PageSize: int.MaxValue),
            cancellationToken);
        var items = readResult.Rows.Select(CandidateListRowMapper.Map).ToArray();

        return Result<IReadOnlyList<CandidateSummaryResponse>>.Success(items);
    }
}