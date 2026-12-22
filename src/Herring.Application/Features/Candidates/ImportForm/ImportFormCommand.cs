using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.Candidates.ImportForm;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;

public sealed record ImportFormCommand(
    long VacancyId,
    long RoundId,
    ImportFormFile? File,
    FormLayoutDefinition? Layout = null,
    bool ConfirmDrift = false) : ICommand<ImportFormResponse>;