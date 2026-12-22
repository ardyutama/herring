using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.EmailTemplates.Get;

public sealed record GetEmailTemplatesQuery(long VacancyId)
    : IQuery<IReadOnlyList<EmailTemplateResponse>>;