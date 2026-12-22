using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;
using Herring.Application.Features.Candidates.UpdateNotes;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class UpdateNotes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/candidates/{candidateId:long}/notes",
                async (
                    long vacancyId,
                    long roundId,
                    long candidateId,
                    UpdateNotesRequest request,
                    ICommandHandler<UpdateCandidateNotesCommand, CandidateDetailsResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new UpdateCandidateNotesCommand(vacancyId, roundId, candidateId, request.Notes),
                        cancellationToken);
                    return result.Match<IResult>(
                        TypedResults.Ok,
                        CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("UpdateCandidateNotes");
    }
}
