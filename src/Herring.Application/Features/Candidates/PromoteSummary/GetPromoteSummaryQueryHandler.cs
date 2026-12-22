using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;
using Herring.Application.Features.Candidates.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.IntakeRounds;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Candidates.PromoteSummary;

internal sealed class GetPromoteSummaryQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<GetPromoteSummaryQuery, IReadOnlyList<CandidateSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<CandidateSummaryResponse>>> Handle(
        GetPromoteSummaryQuery query,
        CancellationToken cancellationToken)
    {
        var vacancy = await dbContext.Vacancies
            .AsNoTracking()
            .Where(item => item.Id == query.VacancyId)
            .Select(item => new { item.Status })
            .SingleOrDefaultAsync(cancellationToken);
        if (vacancy is null)
        {
            return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                VacancyErrors.NotFound(query.VacancyId));
        }

        if (vacancy.Status == VacancyStatus.Closed)
        {
            return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                VacancyErrors.Closed(query.VacancyId));
        }

        var sourceRound = await dbContext.IntakeRounds
            .AsNoTracking()
            .Where(round =>
                round.Id == query.SourceRoundId &&
                round.VacancyId == query.VacancyId)
            .Select(round => new { round.ClosedAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (sourceRound is null)
        {
            return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                IntakeRoundErrors.NotFound(query.SourceRoundId));
        }

        if (sourceRound.ClosedAt is null)
        {
            return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                IntakeRoundErrors.NotClosed(query.SourceRoundId));
        }

        var rows = await dbContext.Candidates
            .AsNoTracking()
            .Where(candidate =>
                candidate.IntakeRoundId == query.SourceRoundId &&
                candidate.HireOutcome == CandidateHireOutcome.None &&
                (candidate.ReviewStatus == CandidateReviewStatus.New ||
                 candidate.ReviewStatus == CandidateReviewStatus.Flagged ||
                 candidate.ReviewStatus == CandidateReviewStatus.Shortlisted))
            .OrderBy(candidate => candidate.SourceSentAt == null)
            .ThenBy(candidate => candidate.SourceSentAt)
            .ThenBy(candidate => candidate.Id)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.FullName,
                candidate.ContactEmail,
                candidate.Notes,
                candidate.ReviewStatus,
                candidate.HireOutcome,
                candidate.SourceSenderName,
                candidate.SourceSenderEmail,
                candidate.SourceSubject,
                candidate.ReceivedAt,
                CvDocumentCount = candidate.CvDocuments.Count,
                candidate.IntakeSource,
                candidate.IsResubmitted,
                candidate.CvLink,
                candidate.ScreenedOut,
                candidate.ScreeningVerdict
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row =>
            {
                var firedRules = row.ScreenedOut ? row.ScreeningVerdict ?? [] : [];
                var screening = CandidateScreeningResponse.From(row.ScreenedOut, firedRules);
                return new CandidateSummaryResponse(
                    row.Id,
                    row.FullName,
                    row.ContactEmail,
                    row.Notes,
                    row.ReviewStatus.ToString().ToLowerInvariant(),
                    row.HireOutcome.ToString().ToLowerInvariant(),
                    row.SourceSenderName,
                    row.SourceSenderEmail,
                    row.SourceSubject,
                    row.ReceivedAt,
                    row.CvDocumentCount,
                    row.IntakeSource.ToString().ToLowerInvariant(),
                    row.IsResubmitted,
                    row.CvLink,
                    screening.ScreenedOut,
                    screening.FiredRules);
            })
            .ToArray();

        return Result<IReadOnlyList<CandidateSummaryResponse>>.Success(items);
    }
}