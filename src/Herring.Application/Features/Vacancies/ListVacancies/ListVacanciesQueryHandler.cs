using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;

namespace Herring.Application.Features.Vacancies;

internal sealed class ListVacanciesQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<ListVacanciesQuery, IReadOnlyList<VacancySummaryResponse>>
{
    public async Task<Result<IReadOnlyList<VacancySummaryResponse>>> Handle(
        ListVacanciesQuery query,
        CancellationToken cancellationToken)
    {
        var vacancies = await VacancyProgress.GetSummariesAsync(
            dbContext,
            cancellationToken);

        return Result<IReadOnlyList<VacancySummaryResponse>>.Success(vacancies);
    }
}
