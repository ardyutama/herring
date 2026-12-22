using Herring.Domain;

namespace Herring.Domain.EmailTemplates;

public sealed record EmailTemplateDeletedDomainEvent(
    long VacancyId,
    EmailTemplateKind Kind) : IDomainEvent;