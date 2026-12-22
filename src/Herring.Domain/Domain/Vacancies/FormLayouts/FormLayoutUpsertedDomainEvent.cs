using Herring.Domain;

namespace Herring.Domain.Vacancies.FormLayouts;

public sealed record FormLayoutUpsertedDomainEvent(
    long VacancyId) : IDomainEvent;