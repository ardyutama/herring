using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.FormLayouts.Upsert;

internal sealed class UpsertFormLayoutCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpsertFormLayoutCommand, FormLayoutResponse>
{
    public async Task<Result<FormLayoutResponse>> Handle(
        UpsertFormLayoutCommand command,
        CancellationToken cancellationToken)
    {
        var upsertResult = await VacancyWrite.ExecuteLockedAsync(
            command.VacancyId,
            dbContext,
            async vacancy =>
            {
                await dbContext.IntakeRounds
                    .Where(round => round.VacancyId == command.VacancyId)
                    .LoadAsync(cancellationToken);

                var result = vacancy.UpsertFormLayout(new FormLayoutDefinition(command.Columns));
                if (result.IsFailure)
                {
                    return Result<FormLayoutResponse>.Failure(result.Error);
                }

                var candidatesUpdated = 0;
                var typedOverridesKept = 0;
                if (vacancy.ActiveRound is not null)
                {
                    var candidates = await dbContext.Candidates
                        .Where(candidate =>
                            candidate.IntakeRoundId == vacancy.ActiveRound.Id &&
                            candidate.IntakeSource == CandidateIntakeSource.Form)
                        .Include(candidate => candidate.FormResponses.Where(response => response.IsCurrent))
                        .ToListAsync(cancellationToken);
                    foreach (var candidate in candidates)
                    {
                        var prefillResult = candidate.PrefillDetailsFromLayout(result.Value);
                        candidate.RefreshCvLink(result.Value);
                        candidate.RefreshScreening(result.Value, vacancy.ScreeningRuleSet);
                        if (prefillResult.Updated)
                        {
                            candidatesUpdated++;
                        }

                        typedOverridesKept += prefillResult.TypedOverridesKept;
                    }
                }

                return FormLayoutResponse.From(
                    result.Value,
                    candidatesUpdated,
                    typedOverridesKept);
            },
            cancellationToken);
        if (upsertResult.IsFailure)
        {
            return Result<FormLayoutResponse>.Failure(upsertResult.Error);
        }

        return upsertResult.Value;
    }
}