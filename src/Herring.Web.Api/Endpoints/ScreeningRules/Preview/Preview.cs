using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.ScreeningRules;
using Herring.Application.Features.ScreeningRules.Preview;

namespace Herring.Web.Api.Endpoints.ScreeningRules;

internal sealed class Preview : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(
                "/api/vacancies/{vacancyId:long}/screening-rules/preview",
                async (
                    long vacancyId,
                    PreviewRequest request,
                    IQueryHandler<PreviewScreeningRulesQuery, ScreeningRulesPreviewResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new PreviewScreeningRulesQuery(vacancyId, request.Rules),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.ScreeningRules)
            .WithName("PreviewScreeningRules");
    }
}