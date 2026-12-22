using Herring.Application.Features.Candidates.List;
using Herring.Domain.Candidates;

namespace Herring.Application.Features.Candidates.Shared;

internal static class CandidateSummaryMapper
{
    public static CandidateSummaryResponse Map(Candidate candidate)
    {
        var screening = CandidateScreeningResponse.From(
            candidate.ScreenedOut,
            candidate.FiredRules);
        return new CandidateSummaryResponse(
            candidate.Id,
            candidate.FullName,
            candidate.ContactEmail,
            candidate.Notes,
            candidate.ReviewStatus.ToString().ToLowerInvariant(),
            candidate.HireOutcome.ToString().ToLowerInvariant(),
            candidate.SourceSenderName,
            candidate.SourceSenderEmail,
            candidate.SourceSubject,
            candidate.ReceivedAt,
            candidate.CvDocuments.Count,
            candidate.IntakeSource.ToString().ToLowerInvariant(),
            candidate.IsResubmitted,
            candidate.CvLink,
            screening.ScreenedOut,
            screening.FiredRules);
    }
}