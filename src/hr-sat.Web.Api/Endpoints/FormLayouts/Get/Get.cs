using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.FormLayouts;
using Herring.Application.Features.FormLayouts.Get;

namespace Herring.Web.Api.Endpoints.FormLayouts;

internal sealed class Get : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/vacancies/{vacancyId:long}/form-layout",
                async (
                    long vacancyId,
                    IQueryHandler<GetFormLayoutQuery, FormLayoutResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new GetFormLayoutQuery(vacancyId),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.FormLayouts)
            .WithName("GetFormLayout");
    }
}