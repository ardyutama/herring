namespace Herring.Domain.Vacancies.FormLayouts;

public sealed record FormLayoutColumn(
    int Ordinal,
    FormLayoutRole? Role,
    string? Label);
