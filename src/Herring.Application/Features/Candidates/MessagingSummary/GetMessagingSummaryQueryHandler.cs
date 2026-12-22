using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;
using Herring.Application.Features.Candidates.Shared;
using Herring.Domain;
using Herring.Domain.IntakeRounds;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Candidates.MessagingSummary;

internal sealed class GetMessagingSummaryQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<GetMessagingSummaryQuery, IReadOnlyList<CandidateSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<CandidateSummaryResponse>>> Handle(
        GetMessagingSummaryQuery query,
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

        var rows = await dbContext.Candidates
            .AsNoTracking()
            .Where(candidate => candidate.IntakeRoundId == query.RoundId)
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
