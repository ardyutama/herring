using hr_sat.Application.Abstractions.Data;
using hr_sat.Domain.Candidates;
using Microsoft.EntityFrameworkCore;

namespace hr_sat.Application.Features.Candidates.Shared;

public sealed class CandidateListReader(IApplicationDbContext dbContext) : ICandidateListReader
{
    public async Task<CandidateListReadResult> ReadAsync(
        CandidateListReadRequest request,
        CancellationToken cancellationToken)
    {
        var roundCandidates = dbContext.Candidates
            .AsNoTracking()
            .Where(candidate => candidate.IntakeRoundId == request.RoundId);

        var summary = await roundCandidates
            .GroupBy(_ => 1)
            .Select(group => new
            {
                New = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.New),
                Flagged = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Flagged),
                Shortlisted = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted),
                Rejected = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Rejected),
                Any = group.Count(candidate => !candidate.ScreenedOut),
                Undecided = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted &&
                    candidate.HireOutcome == CandidateHireOutcome.None),
                Hired = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted &&
                    candidate.HireOutcome == CandidateHireOutcome.Hired),
                Runaway = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted &&
                    candidate.HireOutcome == CandidateHireOutcome.Runaway),
                Declined = group.Count(candidate =>
                    !candidate.ScreenedOut &&
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted &&
                    candidate.HireOutcome == CandidateHireOutcome.Declined),
                ScreenedOut = group.Count(candidate => candidate.ScreenedOut),
                All = group.Count()
            })
            .SingleOrDefaultAsync(cancellationToken);

        var counts = summary is null
            ? new CandidateListReadCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
            : new CandidateListReadCounts(
                summary.New,
                summary.Flagged,
                summary.Shortlisted,
                summary.Rejected,
                summary.Any,
                summary.Undecided,
                summary.Hired,
                summary.Runaway,
                summary.Declined,
                summary.ScreenedOut);

        var total = summary is null
            ? 0
            : request.IncludeScreenedOut
                ? summary.All
                : summary.Any;

        if (total == 0)
        {
            return new CandidateListReadResult([], 0, 0, counts);
        }

        var scoped = request.IncludeScreenedOut
            ? roundCandidates
            : roundCandidates.Where(candidate => !candidate.ScreenedOut);

        var (filtered, hasFilters) = ApplyFilters(scoped, request);
        var filteredTotal = hasFilters
            ? await filtered.CountAsync(cancellationToken)
            : total;

        var page = Math.Max(1, request.Page);
        var offset = (long)(page - 1) * request.PageSize;
        if (filteredTotal == 0 || offset >= filteredTotal)
        {
            return new CandidateListReadResult([], total, filteredTotal, counts);
        }

        var ordered = string.Equals(request.Sort, "oldest", StringComparison.OrdinalIgnoreCase)
            ? filtered
                .OrderBy(candidate => candidate.ReceivedAt == null)
                .ThenBy(candidate => candidate.ReceivedAt)
                .ThenBy(candidate => candidate.Id)
            : filtered
                .OrderBy(candidate => candidate.ReceivedAt == null)
                .ThenByDescending(candidate => candidate.ReceivedAt)
                .ThenBy(candidate => candidate.Id);

        IQueryable<Candidate> paged = page == 1 && request.PageSize == int.MaxValue
            ? ordered
            : ordered.Skip((int)offset).Take(request.PageSize);

        var rawRows = await paged
            .Select(candidate => new
            {
                candidate.Id,
                candidate.FullName,
                candidate.ContactEmail,
                candidate.ContactPhone,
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

        var rows = rawRows
            .Select(row => new CandidateListReadRow(
                row.Id,
                row.FullName,
                row.ContactEmail,
                row.ContactPhone,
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
                row.ScreenedOut,
                row.ScreenedOut ? row.ScreeningVerdict ?? [] : []))
            .ToArray();

        return new CandidateListReadResult(rows, total, filteredTotal, counts);
    }

    private static (IQueryable<Candidate> Query, bool HasFilters) ApplyFilters(
        IQueryable<Candidate> query,
        CandidateListReadRequest request)
    {
        var hasFilters = false;

        var status = Normalize(request.Status);
        if (status is not null && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            hasFilters = true;
            if (Enum.TryParse<CandidateReviewStatus>(status, ignoreCase: true, out var reviewStatus) &&
                Enum.IsDefined(reviewStatus))
            {
                query = query.Where(candidate => candidate.ReviewStatus == reviewStatus);
            }
            else
            {
                query = query.Where(_ => false);
            }
        }

        var outcome = Normalize(request.Outcome);
        if (outcome is not null && !string.Equals(outcome, "any", StringComparison.OrdinalIgnoreCase))
        {
            hasFilters = true;
            if (string.Equals(outcome, "undecided", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(candidate =>
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted &&
                    candidate.HireOutcome == CandidateHireOutcome.None);
            }
            else if (Enum.TryParse<CandidateHireOutcome>(outcome, ignoreCase: true, out var hireOutcome) &&
                     Enum.IsDefined(hireOutcome))
            {
                query = query.Where(candidate =>
                    candidate.ReviewStatus == CandidateReviewStatus.Shortlisted &&
                    candidate.HireOutcome == hireOutcome);
            }
            else
            {
                query = query.Where(_ => false);
            }
        }

        var search = Normalize(request.Query);
        if (search is not null)
        {
            hasFilters = true;
            var needle = search.ToLowerInvariant();
            query = query.Where(candidate =>
                (candidate.FullName != null && candidate.FullName.ToLower().Contains(needle)) ||
                (candidate.ContactEmail != null && candidate.ContactEmail.ToLower().Contains(needle)) ||
                (candidate.ContactPhone != null && candidate.ContactPhone.ToLower().Contains(needle)) ||
                (candidate.SourceSenderName != null && candidate.SourceSenderName.ToLower().Contains(needle)) ||
                (candidate.SourceSenderEmail != null && candidate.SourceSenderEmail.ToLower().Contains(needle)) ||
                (candidate.SourceSubject != null && candidate.SourceSubject.ToLower().Contains(needle)));
        }

        return (query, hasFilters);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
