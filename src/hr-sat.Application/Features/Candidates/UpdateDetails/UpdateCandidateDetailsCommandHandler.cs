using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.GetDetails;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.Candidates.UpdateDetails;

internal sealed class UpdateCandidateDetailsCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpdateCandidateDetailsCommand, CandidateDetailsResponse>
{
    public async Task<Result<CandidateDetailsResponse>> Handle(
        UpdateCandidateDetailsCommand command,
        CancellationToken cancellationToken)
    {
        var updateResult = await RoundWrite.ExecuteCandidateAsync(
            command.VacancyId,
            command.RoundId,
            command.CandidateId,
            dbContext,
            (vacancy, candidateId) => vacancy.UpdateCandidateDetails(
                command.RoundId,
                candidateId,
                command.FullName,
                command.ContactEmail,
                command.ContactPhone),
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
