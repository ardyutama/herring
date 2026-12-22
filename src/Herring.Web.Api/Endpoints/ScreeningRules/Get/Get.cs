using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.ScreeningRules;
using Herring.Application.Features.ScreeningRules.Get;

namespace Herring.Web.Api.Endpoints.ScreeningRules;

internal sealed class Get : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/vacancies/{vacancyId:long}/screening-rules",
                async (
                    long vacancyId,
                    IQueryHandler<GetScreeningRulesQuery, ScreeningRuleSetResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new GetScreeningRulesQuery(vacancyId),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.ScreeningRules)
            .WithName("GetScreeningRules");
    }
}