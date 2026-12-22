using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.Vacancies;

public sealed record PurgeVacancyCommand(long Id) : ICommand;
