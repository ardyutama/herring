using Herring.Domain.Vacancies;

namespace Herring.Web.Api.Endpoints.ScreeningRules;

internal sealed record UpsertRequest(
    IReadOnlyList<ScreeningRule>? Rules);