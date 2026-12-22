using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.Candidates.Delete;

public sealed record DeleteCandidateCommand(long VacancyId, long RoundId, long CandidateId) : ICommand;
