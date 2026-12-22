using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;
using Herring.Application.Features.Candidates.GetDetails;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class GetDetails : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/candidates/{candidateId:long}",
                async (
                    long vacancyId,
                    long roundId,
                    long candidateId,
                    IQueryHandler<GetCandidateDetailsQuery, CandidateDetailsResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new GetCandidateDetailsQuery(vacancyId, roundId, candidateId),
                        cancellationToken);
                    return result.Match<IResult>(
                        TypedResults.Ok,
                        CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("GetCandidateDetails");
    }
}