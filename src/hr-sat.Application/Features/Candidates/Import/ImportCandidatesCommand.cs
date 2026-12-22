using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.Candidates.Import;

public sealed record ImportCandidatesCommand(
    long VacancyId,
    long RoundId,
    IReadOnlyList<ImportCandidateFile>? Files) : ICommand<ImportCandidatesResponse>;
