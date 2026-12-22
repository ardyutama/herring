using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.ScreeningRules.Preview;

internal sealed class PreviewScreeningRulesQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<PreviewScreeningRulesQuery, ScreeningRulesPreviewResponse>
{
    public async Task<Result<ScreeningRulesPreviewResponse>> Handle(
        PreviewScreeningRulesQuery query,
        CancellationToken cancellationToken)
    {
        var layout = await dbContext.FormLayouts
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.VacancyId == query.VacancyId,
                cancellationToken);
        if (layout is null || !layout.IsValid)
        {
            return Result<ScreeningRulesPreviewResponse>.Failure(
                ScreeningRuleSetErrors.SnapshotRequired(query.VacancyId));
        }

        var ruleSetResult = ScreeningRuleSet.Create(
            query.VacancyId,
            layout,
            new ScreeningRuleDefinition(query.Rules));
        if (ruleSetResult.IsFailure)
        {
            return Result<ScreeningRulesPreviewResponse>.Failure(ruleSetResult.Error);
        }

        var ruleSet = ruleSetResult.Value;
        var activeRoundId = await dbContext.IntakeRounds
            .AsNoTracking()
            .Where(round => round.VacancyId == query.VacancyId && round.ClosedAt == null)
            .Select(round => (long?)round.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (!activeRoundId.HasValue)
        {
            return EmptyPreview(ruleSet);
        }

        var activeCandidates = await dbContext.Candidates
            .AsNoTracking()
            .Where(candidate =>
                candidate.IntakeRoundId == activeRoundId.Value &&
                candidate.IntakeSource == CandidateIntakeSource.Form)
            .Select(candidate => new
            {
                candidate.HireOutcome,
                CurrentCells = candidate.FormResponses
                    .Where(response => response.IsCurrent)
                    .Select(response => response.Cells)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var perRuleCounts = new int[ruleSet.Rules.Count];
        var screenedOutCount = 0;
        foreach (var candidate in activeCandidates)
        {
            if (candidate.HireOutcome != CandidateHireOutcome.None || candidate.CurrentCells is null)
            {
                continue;
            }

            var fired = ruleSet.Evaluate(candidate.CurrentCells);
            if (fired.Count > 0)
            {
                screenedOutCount++;
                foreach (var index in fired)
                {
                    perRuleCounts[index]++;
                }
            }
        }

        var perRule = perRuleCounts
            .Select((count, index) => new ScreeningRulePreviewResponse(index, count))
            .ToArray();

        return new ScreeningRulesPreviewResponse(
            activeCandidates.Count,
            screenedOutCount,
            perRule);
    }

    private static Result<ScreeningRulesPreviewResponse> EmptyPreview(
        ScreeningRuleSet ruleSet) =>
        new ScreeningRulesPreviewResponse(
            0,
            0,
            ruleSet.Rules
                .Select((_, index) => new ScreeningRulePreviewResponse(index, 0))
                .ToArray());
}