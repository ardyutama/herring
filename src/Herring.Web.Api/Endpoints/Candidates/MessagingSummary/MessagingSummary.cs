using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;
using Herring.Application.Features.Candidates.MessagingSummary;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class MessagingSummary : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/messaging-summary",
                async (
                    long vacancyId,
                    long roundId,
                    IQueryHandler<
                        GetMessagingSummaryQuery,
                        IReadOnlyList<CandidateSummaryResponse>> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new GetMessagingSummaryQuery(vacancyId, roundId),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("GetMessagingSummary");
    }
}
