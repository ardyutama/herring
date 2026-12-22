using Herring.Application.Abstractions.Messaging;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.ScreeningRules.Preview;

public sealed record PreviewScreeningRulesQuery(
    long VacancyId,
    IReadOnlyList<ScreeningRule>? Rules)
    : IQuery<ScreeningRulesPreviewResponse>;