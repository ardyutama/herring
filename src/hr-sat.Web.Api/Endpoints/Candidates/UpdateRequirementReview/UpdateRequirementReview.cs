using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;
using Herring.Application.Features.Candidates.UpdateRequirementReview;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class UpdateRequirementReview : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/candidates/{candidateId:long}/requirement-reviews/{requirementId:long}",
                async (
                    long vacancyId,
                    long roundId,
                    long candidateId,
                    long requirementId,
                    UpdateRequirementReviewRequest request,
                    ICommandHandler<UpdateCandidateRequirementReviewCommand, CandidateDetailsResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new UpdateCandidateRequirementReviewCommand(
                            vacancyId,
                            roundId,
                            candidateId,
                            requirementId,
                            request.Confirmed),
                        cancellationToken);
                    return result.Match<IResult>(
                        TypedResults.Ok,
                        CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("UpdateCandidateRequirementReview");
    }
}
