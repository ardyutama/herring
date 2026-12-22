using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Vacancies;

namespace Herring.Web.Api.Endpoints.Vacancies;

internal sealed class Close : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/vacancies/{id:long}/close", async (
            long id,
            ICommandHandler<CloseVacancyCommand, VacancyDetailsResponse> handler,
            CancellationToken cancellationToken) =>
        {
            var result = await handler.Handle(new CloseVacancyCommand(id), cancellationToken);
            return result.Match<IResult>(
                TypedResults.Ok,
                CustomResults.Problem);
        })
        .WithTags(Tags.Vacancies)
        .WithName("CloseVacancy");
    }
}