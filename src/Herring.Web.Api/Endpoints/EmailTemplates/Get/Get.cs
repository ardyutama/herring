using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.EmailTemplates;
using Herring.Application.Features.EmailTemplates.Get;

namespace Herring.Web.Api.Endpoints.EmailTemplates;

internal sealed class Get : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/api/vacancies/{vacancyId:long}/email-templates",
                async (
                    long vacancyId,
                    IQueryHandler<GetEmailTemplatesQuery, IReadOnlyList<EmailTemplateResponse>> handler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new GetEmailTemplatesQuery(vacancyId),
                        cancellationToken);
                    return result.Match<IResult>(TypedResults.Ok, CustomResults.Problem);
                })
            .WithTags(Tags.EmailTemplates)
            .WithName("GetEmailTemplates");
    }
}