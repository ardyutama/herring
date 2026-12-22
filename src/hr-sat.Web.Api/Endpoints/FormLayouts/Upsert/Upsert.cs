using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.FormLayouts;
using Herring.Application.Features.FormLayouts.Upsert;

namespace Herring.Web.Api.Endpoints.FormLayouts;

internal sealed class Upsert : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut(
                "/api/vacancies/{vacancyId:long}/form-layout",
                async (
                    long vacancyId,
                    UpsertRequest request,
                    ICommandHandler<UpsertFormLayoutCommand, FormLayoutResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new UpsertFormLayoutCommand(
                            vacancyId,
                            request.Columns),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.FormLayouts)
            .WithName("UpsertFormLayout");
    }
}