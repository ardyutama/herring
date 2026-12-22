using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.IntakeRounds;
using Herring.Application.Features.IntakeRounds.Close;

namespace Herring.Web.Api.Endpoints.IntakeRounds;

internal sealed class Close : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/close",
                async (
                    long vacancyId,
                    long roundId,
                    ICommandHandler<CloseIntakeRoundCommand, IntakeRoundResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new CloseIntakeRoundCommand(vacancyId, roundId),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.IntakeRounds)
            .WithName("CloseIntakeRound");
    }
}