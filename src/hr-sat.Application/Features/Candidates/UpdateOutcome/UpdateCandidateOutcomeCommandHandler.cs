using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.GetDetails;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.Candidates.UpdateOutcome;

internal sealed class UpdateCandidateOutcomeCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpdateCandidateOutcomeCommand, CandidateDetailsResponse>
{
    public async Task<Result<CandidateDetailsResponse>> Handle(
        UpdateCandidateOutcomeCommand command,
        CancellationToken cancellationToken)
    {
        if (!EnumParsing.TryParseDefined<CandidateHireOutcome>(
                command.Outcome,
                out var outcome))
        {
            return Result<CandidateDetailsResponse>.Failure(
                CandidateErrors.Invalid(new Dictionary<string, string[]>
                {
                    ["outcome"] = ["Hire outcome must be none, hired, runaway, or declined."]
                }));
        }

        var updateResult = await RoundWrite.ExecuteCandidateAsync(
            command.VacancyId,
            command.RoundId,
            command.CandidateId,
            dbContext,
            (vacancy, candidateId) => vacancy.SetCandidateHireOutcome(
                command.RoundId,
                candidateId,
                outcome,
                command.Note),
            cancellationToken);
        if (updateResult.IsFailure)
        {
            return Result<CandidateDetailsResponse>.Failure(updateResult.Error);
        }

        return await CandidateDetailsReader.ReadAsync(
            command.VacancyId,
            command.RoundId,
            command.CandidateId,
            dbContext,
            cancellationToken);
    }
}