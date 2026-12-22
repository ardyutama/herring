using Herring.Application.Abstractions.Messaging;
using Herring.Domain.Vacancies.FormLayouts;

namespace Herring.Application.Features.FormLayouts.Upsert;

public sealed record UpsertFormLayoutCommand(
    long VacancyId,
    IReadOnlyList<FormLayoutColumn>? Columns)
    : ICommand<FormLayoutResponse>;