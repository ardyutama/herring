using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.EmailTemplates.Upsert;

public sealed record UpsertEmailTemplateCommand(
    long VacancyId,
    string? Kind,
    string? Subject,
    string? Body)
    : ICommand<EmailTemplateResponse>;