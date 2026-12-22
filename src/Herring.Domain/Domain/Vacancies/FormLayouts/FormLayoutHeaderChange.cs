namespace Herring.Domain.Vacancies.FormLayouts;

public sealed record FormLayoutHeaderChange(
    int Ordinal,
    string Was,
    string Now,
    bool UsedByScreeningRule = false);
