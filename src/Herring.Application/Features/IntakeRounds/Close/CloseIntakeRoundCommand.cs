using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.IntakeRounds;

namespace Herring.Application.Features.IntakeRounds.Close;

public sealed record CloseIntakeRoundCommand(long VacancyId, long RoundId)
    : ICommand<IntakeRoundResponse>;