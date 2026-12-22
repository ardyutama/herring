using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.Import;

namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed class Import : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(
                "/api/vacancies/{vacancyId:long}/rounds/{roundId:long}/candidates/import",
                async (
                    long vacancyId,
                    long roundId,
                    HttpRequest request,
                    ICommandHandler<ImportCandidatesCommand, ImportCandidatesResponse> handler,
                    CancellationToken cancellationToken) =>
                {
                    var importRequest = await ImportRequest.ReadAsync(request, cancellationToken);
                    if (importRequest.IsFailure)
                    {
                        return CustomResults.Problem(importRequest.Error);
                    }

                    await using var input = importRequest.Value;
                    var result = await handler.Handle(
                        new ImportCandidatesCommand(vacancyId, roundId, input.Files),
                        cancellationToken);
                    return result.Match<IResult>(
                        TypedResults.Ok,
                        CustomResults.Problem);
                })
            .WithTags(Tags.Candidates)
            .WithName("ImportCandidates")
            .DisableAntiforgery();
    }
}