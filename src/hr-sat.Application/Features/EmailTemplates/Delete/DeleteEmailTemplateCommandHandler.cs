using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.EmailTemplates;

namespace Herring.Application.Features.EmailTemplates.Delete;

internal sealed class DeleteEmailTemplateCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<DeleteEmailTemplateCommand>
{
    public async Task<Result> Handle(
        DeleteEmailTemplateCommand command,
        CancellationToken cancellationToken)
    {
        if (!EmailTemplateKindExtensions.TryParse(command.Kind, out var kind))
        {
            return InvalidKind();
        }

        return await VacancyWrite.ExecuteAsync(
            command.VacancyId,
            dbContext,
            vacancy => vacancy.DeleteEmailTemplate(kind),
            cancellationToken);
    }

    private static ValidationError InvalidKind() => EmailTemplateErrors.Invalid(
        new Dictionary<string, string[]>
        {
            ["kind"] = ["Kind must be shortlisted or rejected."]
        });
}