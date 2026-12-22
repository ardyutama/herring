using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.ScreeningRules.Upsert;

internal sealed class UpsertScreeningRulesCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpsertScreeningRulesCommand, ScreeningRuleSetResponse>
{
    public async Task<Result<ScreeningRuleSetResponse>> Handle(
        UpsertScreeningRulesCommand command,
        CancellationToken cancellationToken)
    {
        var upsertResult = await VacancyWrite.ExecuteLockedAsync<ScreeningRuleSetResponse>(
            command.VacancyId,
            dbContext,
            async vacancy =>
            {
                var result = vacancy.UpsertScreeningRules(
                    new ScreeningRuleDefinition(command.Rules));
                if (result.IsFailure)
                {
                    return Result<ScreeningRuleSetResponse>.Failure(result.Error);
                }

                if (result.Value.Id == 0)
                {
                    dbContext.ScreeningRuleSets.Add(result.Value);
                }

                var activeRoundId = await dbContext.IntakeRounds
                    .AsNoTracking()
                    .Where(round => round.VacancyId == command.VacancyId && round.ClosedAt == null)
                    .Select(round => (long?)round.Id)
                    .SingleOrDefaultAsync(cancellationToken);
                if (activeRoundId.HasValue)
                {
                    await ActiveRoundScreeningRefresher.RefreshAsync(
                        activeRoundId.Value,
                        vacancy.FormLayout,
                        result.Value,
                        dbContext,
                        cancellationToken);
                }

                return ScreeningRuleSetResponse.From(result.Value);
            },
            cancellationToken);
        return upsertResult.IsFailure
            ? Result<ScreeningRuleSetResponse>.Failure(upsertResult.Error)
            : upsertResult.Value;
    }
}