namespace Herring.Application.Abstractions.Data;

public sealed record CandidateListReadResult(
    IReadOnlyList<CandidateListReadRow> Rows,
    int Total,
    int FilteredTotal,
    CandidateListReadCounts Counts);