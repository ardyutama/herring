using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.EmailTemplates.Delete;

public sealed record DeleteEmailTemplateCommand(long VacancyId, string? Kind) : ICommand;