using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.EmailTemplates.Sources;

public sealed record GetTemplateSourcesQuery(long VacancyId, string? Kind)
    : IQuery<IReadOnlyList<EmailTemplateSourceResponse>>;