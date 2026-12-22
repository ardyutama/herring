using Herring.Domain;

namespace Herring.Domain.Vacancies;

public sealed record ScreeningRuleSetUpsertedDomainEvent(
    long VacancyId) : IDomainEvent;