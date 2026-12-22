using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Shared;
using Herring.Domain;

namespace Herring.Application.Features.Vacancies;

internal sealed class UpdateVacancyCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpdateVacancyCommand, VacancyDetailsResponse>
{
    public async Task<Result<VacancyDetailsResponse>> Handle(
        UpdateVacancyCommand command,
        CancellationToken cancellationToken)
    {
        var updateResult = await VacancyWrite.ExecuteAsync(
            command.Id,
            dbContext,
            vacancy => vacancy.UpdateDefinition(
                command.Title,
                command.OpenedOn,
                command.Requirements,
                command.NeededHires),
            cancellationToken);

        if (updateResult.IsFailure)
        {
            return Result<VacancyDetailsResponse>.Failure(updateResult.Error);
        }

        return await VacancyProgress.GetDetailsAsync(updateResult.Value, dbContext, cancellationToken);
    }
}
