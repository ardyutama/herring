using Herring.Domain.Vacancies;

namespace Herring.Web.Api.Endpoints.ScreeningRules;

internal sealed record PreviewRequest(
    IReadOnlyList<ScreeningRule>? Rules);