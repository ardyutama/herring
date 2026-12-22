using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.GetDetails;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.Candidates.UpdateReview;

internal sealed class UpdateCandidateReviewCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpdateCandidateReviewCommand, CandidateDetailsResponse>
{
    public async Task<Result<CandidateDetailsResponse>> Handle(
        UpdateCandidateReviewCommand command,
        CancellationToken cancellationToken)
    {
        if (!EnumParsing.TryParseDefined<CandidateReviewStatus>(
                command.ReviewStatus,
                out var reviewStatus))
        {
            return Result<CandidateDetailsResponse>.Failure(
                CandidateErrors.Invalid(new Dictionary<string, string[]>
                {
                    ["reviewStatus"] = ["Review status must be shortlisted, flagged, or rejected."]
                }));
        }

        var updateResult = await RoundWrite.ExecuteCandidateAsync(
            command.VacancyId,
            command.RoundId,
            command.CandidateId,
            dbContext,
            (vacancy, candidateId) => vacancy.ReviewCandidate(
                command.RoundId,
                candidateId,
                reviewStatus,
                command.Notes),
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
