using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.IntakeRounds;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Candidates.List;

internal sealed class ListCandidatesQueryHandler(
    IApplicationDbContext dbContext,
    ICandidateListReader candidateListReader)
    : IQueryHandler<ListCandidatesQuery, CandidateListResponse>
{
    private const int PageSize = 100;

    public async Task<Result<CandidateListResponse>> Handle(
        ListCandidatesQuery query,
        CancellationToken cancellationToken)
    {
        var vacancyExists = await dbContext.Vacancies
            .AsNoTracking()
            .AnyAsync(vacancy => vacancy.Id == query.VacancyId, cancellationToken);
        if (!vacancyExists)
        {
            return Result<CandidateListResponse>.Failure(
                CandidateErrors.NotFound(query.VacancyId));
        }

        var roundExists = await dbContext.IntakeRounds
            .AsNoTracking()
            .AnyAsync(
                item => item.Id == query.RoundId && item.VacancyId == query.VacancyId,
                cancellationToken);
        if (!roundExists)
        {
            return Result<CandidateListResponse>.Failure(
                IntakeRoundErrors.NotFound(query.RoundId));
        }

        var page = Math.Max(1, query.Page);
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
                page,
                PageSize),
            cancellationToken);
        var items = readResult.Rows.Select(CandidateListRowMapper.Map).ToArray();

        return new CandidateListResponse(
            items,
            page,
            PageSize,
            readResult.Total,
            readResult.FilteredTotal,
            new CandidateListCountsResponse(
                new CandidateStatusCountsResponse(
                    readResult.Counts.New,
                    readResult.Counts.Flagged,
                    readResult.Counts.Shortlisted,
                    readResult.Counts.Rejected),
                new CandidateOutcomeCountsResponse(
                    readResult.Counts.Any,
                    readResult.Counts.Undecided,
                    readResult.Counts.Hired,
                    readResult.Counts.Runaway,
                    readResult.Counts.Declined),
                readResult.Counts.ScreenedOut));
    }
}
