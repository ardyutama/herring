using Herring.Application.Abstractions.Messaging;
using Herring.Domain;

namespace Herring.Application.Features.Vacancies;

public sealed record CloseVacancyCommand(long Id) : ICommand<VacancyDetailsResponse>;
