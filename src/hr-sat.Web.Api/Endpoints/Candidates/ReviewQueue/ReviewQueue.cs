using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;
using Herring.Application.Features.Candidates.ReviewQueue;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class ReviewQueue : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/review-queue",
                async (
                    long vacancyId,
                    long roundId,
                    string? status,
                    string? outcome,
                    string? query,
                    string? sort,
                    string? screened,
                    IQueryHandler<
                        GetReviewQueueQuery,
                        IReadOnlyList<CandidateSummaryResponse>> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new GetReviewQueueQuery(
                            vacancyId,
                            roundId,
                            status,
                            outcome,
                            query,
                            sort,
                            screened),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("GetReviewQueue");
    }
}