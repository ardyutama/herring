using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.Candidates.GetCvDocument;

public sealed record GetCvDocumentQuery(
    long VacancyId,
    long RoundId,
    long CandidateId,
    long DocumentId) : IQuery<CvDocumentDownloadResponse>;
