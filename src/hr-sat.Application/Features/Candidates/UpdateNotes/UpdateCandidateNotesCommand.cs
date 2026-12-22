using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.Candidates;

namespace Herring.Application.Features.Candidates.UpdateNotes;

public sealed record UpdateCandidateNotesCommand(
    long VacancyId,
    long RoundId,
    long CandidateId,
    string? Notes) : ICommand<CandidateDetailsResponse>;
