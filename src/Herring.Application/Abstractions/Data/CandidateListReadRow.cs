using Herring.Domain.Vacancies;

namespace Herring.Application.Abstractions.Data;

public sealed record CandidateListReadRow(
    long Id,
    string? FullName,
    string? ContactEmail,
    string? ContactPhone,
    string? Notes,
    string ReviewStatus,
    string HireOutcome,
    string? SourceSenderName,
    string? SourceSenderEmail,
    string? SourceSubject,
    DateTimeOffset? SourceSentAt,
    int CvDocumentCount,
    string IntakeSource,
    bool IsResubmitted,
    string? CvLink,
    bool ScreenedOut,
    IReadOnlyList<ScreeningRuleMatch> FiredRules);