using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Shared;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.IntakeRounds;
using Herring.Domain.Vacancies;

namespace Herring.Application.Features.Candidates.ImportForm;

internal sealed class ImportFormCommandHandler(
    IApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : ICommandHandler<ImportFormCommand, ImportFormResponse>
{
    public async Task<Result<ImportFormResponse>> Handle(
        ImportFormCommand command,
        CancellationToken cancellationToken)
    {
        ParsedFormCsv parsedCsv;
        try
        {
            parsedCsv = await FormCsvParser.ParseAsync(
                command.File!.Content,
                cancellationToken);
        }
        catch (FormCsvParseException exception)
        {
            return Result<ImportFormResponse>.Failure(
                CandidateErrors.InvalidFormCsv(exception.Message));
        }
        catch (IOException)
        {
            return Result<ImportFormResponse>.Failure(
                CandidateErrors.InvalidFormCsv("The CSV could not be read."));
        }

        var writeResult = await RoundWrite.ExecuteAsync(
            command.VacancyId,
            command.RoundId,
            dbContext,
            EnsureCanReceiveFormImport,
            async (vacancy, round) => await FormImportPipeline.ExecuteAsync(
                command,
                vacancy,
                round,
                parsedCsv,
                dbContext,
                timeProvider,
                cancellationToken),
            cancellationToken);

        return writeResult.IsFailure
            ? Result<ImportFormResponse>.Failure(writeResult.Error)
            : writeResult.Value;
    }

    private static Result<IntakeRound> EnsureCanReceiveFormImport(
        Vacancy vacancy,
        long roundId)
    {
        var result = vacancy.EnsureCanReceiveCandidateImport(roundId);
        if (result.IsFailure && result.Error is ValidationError validationError &&
            validationError.Errors.ContainsKey("status"))
        {
            return Result<IntakeRound>.Failure(Error.Conflict(
                "Candidates.FormImportLifecycleConflict",
                result.Error.Message));
        }

        return result;
    }
}
