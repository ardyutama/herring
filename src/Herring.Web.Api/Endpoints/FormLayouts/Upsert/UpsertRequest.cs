using Herring.Domain.Vacancies.FormLayouts;

namespace Herring.Web.Api.Endpoints.FormLayouts;

internal sealed record UpsertRequest(
    IReadOnlyList<FormLayoutColumn>? Columns);