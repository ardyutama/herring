using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.List;
using Herring.Application.Features.Candidates.Shared;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.IntakeRounds;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Candidates.PromoteCandidates;

internal sealed class PromoteCandidatesCommandHandler(
    IApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : ICommandHandler<PromoteCandidatesCommand, IReadOnlyList<CandidateSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<CandidateSummaryResponse>>> Handle(
        PromoteCandidatesCommand command,
        CancellationToken cancellationToken)
    {
        return await VacancyWrite.ExecuteLockedAsync<IReadOnlyList<CandidateSummaryResponse>>(
            command.VacancyId,
            dbContext,
            async vacancy =>
            {
                await dbContext.IntakeRounds
                    .Where(round => round.VacancyId == command.VacancyId)
                    .LoadAsync(cancellationToken);

                var roundIds = vacancy.Rounds.Select(round => round.Id).ToArray();
                await dbContext.Candidates
                    .Where(candidate => roundIds.Contains(candidate.IntakeRoundId))
                    .Include(candidate => candidate.FormResponses.Where(response => response.IsCurrent))
                    .Include(candidate => candidate.CvDocuments)
                    .LoadAsync(cancellationToken);

                if (vacancy.Status == VacancyStatus.Closed)
                {
                    return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                        VacancyErrors.Closed(command.VacancyId));
                }

                var targetRound = vacancy.Rounds.SingleOrDefault(round => round.Id == command.RoundId);
                if (targetRound is null)
                {
                    return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                        IntakeRoundErrors.NotFound(command.RoundId));
                }

                if (!targetRound.IsOpen)
                {
                    if (vacancy.ActiveRound is null)
                    {
                        return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                            IntakeRoundErrors.NoActiveRound(command.VacancyId));
                    }

                    return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                        IntakeRoundErrors.Closed(command.RoundId));
                }

                var promotionResult = vacancy.PromoteCandidates(
                    command.SourceRoundId,
                    command.CandidateIds,
                    timeProvider.GetUtcNow());
                if (promotionResult.IsFailure)
                {
                    return Result<IReadOnlyList<CandidateSummaryResponse>>.Failure(
                        promotionResult.Error);
                }

                return promotionResult.Value
                    .OrderBy(candidate => candidate.ImportedAt)
                    .ThenBy(candidate => candidate.Id)
                    .Select(CandidateSummaryMapper.Map)
                    .ToArray();
            },
            cancellationToken);
    }
}