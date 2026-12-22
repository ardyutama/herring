using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.EmailTemplates.Render;

public sealed record RenderEmailTemplateQuery(
    long VacancyId,
    long CandidateId,
    string? Subject,
    string? Body)
    : IQuery<RenderedEmailTemplateResponse>;