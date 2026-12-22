using Herring.Application.Abstractions.Messaging;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.ScreeningRules.Upsert;

public sealed record UpsertScreeningRulesCommand(
    long VacancyId,
    IReadOnlyList<ScreeningRule>? Rules)
    : ICommand<ScreeningRuleSetResponse>;