using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates.GetDetails;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.Candidates.UpdateNotes;

internal sealed class UpdateCandidateNotesCommandHandler(IApplicationDbContext dbContext)
    : ICommandHandler<UpdateCandidateNotesCommand, CandidateDetailsResponse>
{
    public async Task<Result<CandidateDetailsResponse>> Handle(
        UpdateCandidateNotesCommand command,
        CancellationToken cancellationToken)
    {
        var updateResult = await RoundWrite.ExecuteCandidateAsync(
            command.VacancyId,
            command.RoundId,
            command.CandidateId,
            dbContext,
            (vacancy, candidateId) => vacancy.UpdateCandidateNotes(
                command.RoundId,
                candidateId,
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
