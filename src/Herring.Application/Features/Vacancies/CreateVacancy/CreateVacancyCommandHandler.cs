using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.Vacancies;

internal sealed class CreateVacancyCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<CreateVacancyCommand, VacancyDetailsResponse>
{
    public async Task<Result<VacancyDetailsResponse>> Handle(
        CreateVacancyCommand command,
        CancellationToken cancellationToken)
    {
        var createResult = Vacancy.Create(
            command.Title,
            command.OpenedOn,
            command.Requirements,
            command.NeededHires);
        if (createResult.IsFailure)
        {
            return Result<VacancyDetailsResponse>.Failure(createResult.Error);
        }

        var vacancy = createResult.Value;

        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(cancellationToken);

        return VacancyDetailsResponse.From(vacancy);
    }
}
