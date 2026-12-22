using Herring.Application.Abstractions.Messaging;
using Herring.Domain;

namespace Herring.Application.Features.Vacancies;

public sealed record UpdateVacancyCommand(
    long Id,
    string? Title,
    DateOnly OpenedOn,
    IReadOnlyList<string?>? Requirements,
    int? NeededHires) : ICommand<VacancyDetailsResponse>;
