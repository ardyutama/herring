namespace Herring.Application.Features.EmailTemplates;

public sealed record RenderedEmailTemplateResponse(string Subject, string Body);