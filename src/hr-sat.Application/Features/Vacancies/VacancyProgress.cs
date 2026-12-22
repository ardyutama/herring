using Herring.Application.Abstractions.Data;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Vacancies;

internal static class VacancyProgress
{
    public static async Task<IReadOnlyList<VacancySummaryResponse>> GetSummariesAsync(
        IApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var vacancies = await dbContext.Vacancies
            .AsNoTracking()
            .OrderBy(vacancy => vacancy.CreatedAt)
            .ThenBy(vacancy => vacancy.Id)
            .ToListAsync(cancellationToken);
        if (vacancies.Count == 0)
        {
            return [];
        }

        var vacancyIds = vacancies.Select(vacancy => vacancy.Id).ToArray();
        var aggregates = await (
            from round in dbContext.IntakeRounds.AsNoTracking()
            where vacancyIds.Contains(round.VacancyId)
            join candidate in dbContext.Candidates.AsNoTracking()
                on round.Id equals candidate.IntakeRoundId
            group candidate by round.VacancyId into grouped
            select new VacancyAggregate(
                grouped.Key,
                grouped.Count(c => !c.ScreenedOut),
                grouped.Count(c => !c.ScreenedOut && c.ReviewStatus == CandidateReviewStatus.New),
                grouped.Count(c => !c.ScreenedOut && c.ReviewStatus == CandidateReviewStatus.Flagged),
                grouped.Count(c => !c.ScreenedOut && c.ReviewStatus == CandidateReviewStatus.Shortlisted),
                grouped.Count(c => !c.ScreenedOut && c.ReviewStatus == CandidateReviewStatus.Rejected),
                grouped.Count(c => c.HireOutcome == CandidateHireOutcome.Hired)))
            .ToDictionaryAsync(item => item.VacancyId, cancellationToken);

        return vacancies
            .Select(vacancy => ProjectSummary(vacancy, aggregates.GetValueOrDefault(vacancy.Id)))
            .ToArray();
    }

    public static async Task<VacancyDetailsResponse> GetDetailsAsync(
        Vacancy vacancy,
        IApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var rounds = await dbContext.IntakeRounds
            .AsNoTracking()
            .Where(round => round.VacancyId == vacancy.Id)
            .OrderBy(round => round.RoundNumber)
            .ToListAsync(cancellationToken);
        var roundIds = rounds.Select(round => round.Id).ToArray();
        var roundAggregates = roundIds.Length == 0
            ? new Dictionary<long, RoundAggregate>()
            : await dbContext.Candidates
                .AsNoTracking()
                .Where(candidate => roundIds.Contains(candidate.IntakeRoundId))
                .GroupBy(candidate => candidate.IntakeRoundId)
                .Select(grouped => new RoundAggregate(
                    grouped.Key,
                    grouped.Count(),
                    grouped.Count(c => !c.ScreenedOut),
                    grouped.Count(c =>
                        !c.ScreenedOut &&
                        (c.ReviewStatus == CandidateReviewStatus.Shortlisted ||
                         c.ReviewStatus == CandidateReviewStatus.Rejected)),
                    grouped.Count(c => c.HireOutcome == CandidateHireOutcome.Hired)))
                .ToDictionaryAsync(item => item.RoundId, cancellationToken);

        var visibleTotal = roundAggregates.Values.Sum(item => item.VisibleTotal);
        var decided = roundAggregates.Values.Sum(item => item.Decided);
        var activeHires = roundAggregates.Values.Sum(item => item.ActiveHires);

        var progress = new VacancyProgressResponse(decided, visibleTotal);
        var hiring = vacancy.NeededHires.HasValue
            ? new VacancyHiringResponse(vacancy.NeededHires.Value, activeHires)
            : null;

        return VacancyDetailsResponse.From(
            vacancy,
            progress,
            rounds.Select(round => new VacancyRoundResponse(
                round.Id,
                round.RoundNumber,
                round.Name,
                round.IsOpen ? "open" : "closed",
                round.ClosedAt,
                roundAggregates.TryGetValue(round.Id, out var agg) ? agg.Total : 0)).ToArray(),
            hiring);
    }

    private static VacancySummaryResponse ProjectSummary(
        Vacancy vacancy,
        VacancyAggregate? aggregate)
    {
        var visibleTotal = aggregate?.VisibleTotal ?? 0;
        var countNew = aggregate?.New ?? 0;
        var countFlagged = aggregate?.Flagged ?? 0;
        var countShortlisted = aggregate?.Shortlisted ?? 0;
        var countRejected = aggregate?.Rejected ?? 0;
        var activeHires = aggregate?.ActiveHires ?? 0;

        return new VacancySummaryResponse(
            vacancy.Id,
            vacancy.Title,
            vacancy.OpenedOn,
            vacancy.Status == VacancyStatus.Open ? "open" : "closed",
            new VacancyProgressResponse(countShortlisted + countRejected, visibleTotal),
            new VacancyReviewCountsResponse(
                countNew,
                countFlagged,
                countShortlisted,
                countRejected),
            vacancy.NeededHires.HasValue
                ? new VacancyHiringResponse(vacancy.NeededHires.Value, activeHires)
                : null);
    }

    private sealed record VacancyAggregate(
        long VacancyId,
        int VisibleTotal,
        int New,
        int Flagged,
        int Shortlisted,
        int Rejected,
        int ActiveHires);

    private sealed record RoundAggregate(
        long RoundId,
        int Total,
        int VisibleTotal,
        int Decided,
        int ActiveHires);
}