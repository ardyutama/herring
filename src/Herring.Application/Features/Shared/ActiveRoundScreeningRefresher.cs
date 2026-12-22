using Herring.Application.Abstractions.Data;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Shared;

internal static class ActiveRoundScreeningRefresher
{
    public static async Task RefreshAsync(
        long roundId,
        FormLayout? layout,
        ScreeningRuleSet? ruleSet,
        IApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var snapshots = await dbContext.Candidates
            .AsNoTracking()
            .Where(candidate =>
                candidate.IntakeRoundId == roundId &&
                candidate.IntakeSource == CandidateIntakeSource.Form &&
                candidate.HireOutcome == CandidateHireOutcome.None)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.ScreenedOut,
                candidate.ScreeningVerdict,
                CurrentCells = candidate.FormResponses
                    .Where(response => response.IsCurrent)
                    .Select(response => response.Cells)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        if (snapshots.Count == 0)
        {
            return;
        }

        var hasRules = layout is not null && ruleSet is { Rules.Count: > 0 };
        var changes = new Dictionary<long, IReadOnlyList<ScreeningRuleMatch>>();

        foreach (var row in snapshots)
        {
            IReadOnlyList<ScreeningRuleMatch> firedRules =
                hasRules && row.CurrentCells is not null
                    ? ruleSet!.EvaluateWithDisplay(row.CurrentCells, layout!)
                    : [];
            var nextScreenedOut = firedRules.Count > 0;
            var nextVerdict = nextScreenedOut ? firedRules : null;

            if (row.ScreenedOut != nextScreenedOut || !VerdictsEqual(row.ScreeningVerdict, nextVerdict))
            {
                changes[row.Id] = firedRules;
            }
        }

        if (changes.Count == 0)
        {
            return;
        }

        var changedIds = changes.Keys.ToArray();
        var candidates = await dbContext.Candidates
            .Where(candidate => changedIds.Contains(candidate.Id))
            .ToListAsync(cancellationToken);

        foreach (var candidate in candidates)
        {
            candidate.ApplyScreening(changes[candidate.Id]);
        }
    }

    private static bool VerdictsEqual(
        IReadOnlyList<ScreeningRuleMatch>? left,
        IReadOnlyList<ScreeningRuleMatch>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }

        return true;
    }
}
