using Herring.Application.Abstractions.Messaging;
using Herring.Application.Features.IntakeRounds;

namespace Herring.Application.Features.IntakeRounds.Create;

public sealed record CreateIntakeRoundCommand(long VacancyId, string? Name)
    : ICommand<IntakeRoundResponse>;