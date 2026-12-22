using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;
using Herring.Application.Features.Candidates.UpdateReview;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class UpdateReview : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/candidates/{candidateId:long}/review",
                async (
                    long vacancyId,
                    long roundId,
                    long candidateId,
                    UpdateReviewRequest request,
                    ICommandHandler<UpdateCandidateReviewCommand, CandidateDetailsResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new UpdateCandidateReviewCommand(
                            vacancyId,
                            roundId,
                            candidateId,
                            request.ReviewStatus,
                            request.Notes),
                        cancellationToken);
                    return result.Match<IResult>(
                        TypedResults.Ok,
                        CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("UpdateCandidateReview");
    }
}
