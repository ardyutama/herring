using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;
using Herring.Application.Features.Candidates.UpdateDetails;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class UpdateDetails : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/candidates/{candidateId:long}/details",
                async (
                    long vacancyId,
                    long roundId,
                    long candidateId,
                    UpdateDetailsRequest request,
                    ICommandHandler<UpdateCandidateDetailsCommand, CandidateDetailsResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new UpdateCandidateDetailsCommand(
                            vacancyId,
                            roundId,
                            candidateId,
                            request.FullName,
                            request.ContactEmail,
                            request.ContactPhone),
                        cancellationToken);
                    return result.Match<IResult>(
                        TypedResults.Ok,
                        CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("UpdateCandidateDetails");
    }
}
