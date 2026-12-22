namespace Herring.Domain.Vacancies;

public sealed record ScreeningRuleDefinition(
    IReadOnlyList<ScreeningRule>? Rules);