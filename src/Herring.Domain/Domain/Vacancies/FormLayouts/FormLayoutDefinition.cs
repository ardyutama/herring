namespace Herring.Domain.Vacancies.FormLayouts;

public sealed record FormLayoutDefinition(
    IReadOnlyList<FormLayoutColumn>? Columns);