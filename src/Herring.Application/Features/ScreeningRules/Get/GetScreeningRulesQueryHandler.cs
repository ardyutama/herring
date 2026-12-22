using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.ScreeningRules.Get;

internal sealed class GetScreeningRulesQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<GetScreeningRulesQuery, ScreeningRuleSetResponse>
{
    public async Task<Result<ScreeningRuleSetResponse>> Handle(
        GetScreeningRulesQuery query,
        CancellationToken cancellationToken)
    {
        var ruleSet = await dbContext.ScreeningRuleSets
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.VacancyId == query.VacancyId,
                cancellationToken);
        return ruleSet is null
            ? Result<ScreeningRuleSetResponse>.Failure(
                ScreeningRuleSetErrors.NotFound(query.VacancyId))
            : ScreeningRuleSetResponse.From(ruleSet);
    }
}