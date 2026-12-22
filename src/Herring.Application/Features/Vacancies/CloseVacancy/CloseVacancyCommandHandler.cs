using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Shared;
using Herring.Domain;

namespace Herring.Application.Features.Vacancies;

internal sealed class CloseVacancyCommandHandler(
    IApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : ICommandHandler<CloseVacancyCommand, VacancyDetailsResponse>
{
    public async Task<Result<VacancyDetailsResponse>> Handle(
        CloseVacancyCommand command,
        CancellationToken cancellationToken)
    {
        var closeResult = await VacancyWrite.ExecuteAsync(
            command.Id,
            dbContext,
            vacancy => vacancy.Close(timeProvider.GetUtcNow()),
            cancellationToken);

        if (closeResult.IsFailure)
        {
            return Result<VacancyDetailsResponse>.Failure(closeResult.Error);
        }

        return await VacancyProgress.GetDetailsAsync(closeResult.Value, dbContext, cancellationToken);
    }
}
