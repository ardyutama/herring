using Herring.Domain;

namespace Herring.Domain.EmailTemplates;

public sealed record EmailTemplateUpsertedDomainEvent(
    long VacancyId,
    EmailTemplateKind Kind) : IDomainEvent;