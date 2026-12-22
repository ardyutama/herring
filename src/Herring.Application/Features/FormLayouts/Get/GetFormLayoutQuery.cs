using Herring.Application.Abstractions.Messaging;

namespace Herring.Application.Features.FormLayouts.Get;

public sealed record GetFormLayoutQuery(long VacancyId) : IQuery<FormLayoutResponse>;