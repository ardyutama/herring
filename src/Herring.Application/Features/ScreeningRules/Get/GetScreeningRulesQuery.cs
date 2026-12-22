using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.ScreeningRules.Get;

public sealed record GetScreeningRulesQuery(long VacancyId)
    : IQuery<ScreeningRuleSetResponse>;