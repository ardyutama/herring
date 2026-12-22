using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.GetDetails;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.Candidates.UpdateRequirementReview;

internal sealed class UpdateCandidateRequirementReviewCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpdateCandidateRequirementReviewCommand, CandidateDetailsResponse>
{
    public async Task<Result<CandidateDetailsResponse>> Handle(
        UpdateCandidateRequirementReviewCommand command,
        CancellationToken cancellationToken)
    {
        var requirementExists = await dbContext.VacancyRequirements.AnyAsync(
            requirement => requirement.Id == command.RequirementId &&
                requirement.VacancyId == command.VacancyId,
            cancellationToken);
        if (!requirementExists)
        {
            return Result<CandidateDetailsResponse>.Failure(CandidateErrors.NotFound(command.RequirementId));
        }

        var updateResult = await RoundWrite.ExecuteCandidateAsync(
            command.VacancyId,
            command.RoundId,
            command.CandidateId,
            dbContext,
            (vacancy, candidateId) => vacancy.ReviewCandidateRequirement(
                command.RoundId,
                candidateId,
                command.RequirementId,
                command.Confirmed),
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
