using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Vacancies;

namespace Herring.Web.Api.Endpoints.Vacancies;

internal sealed class Update : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/vacancies/{id:long}", async (
            long id,
            UpdateRequest request,
            ICommandHandler<UpdateVacancyCommand, VacancyDetailsResponse> handler,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateVacancyCommand(
                id,
                request.Title,
                request.OpenedOn,
                request.Requirements,
                request.NeededHires);
            var result = await handler.Handle(command, cancellationToken);
            return result.Match<IResult>(
                TypedResults.Ok,
                CustomResults.Problem);
        })
        .WithTags(Tags.Vacancies)
        .WithName("UpdateVacancy");
    }
}