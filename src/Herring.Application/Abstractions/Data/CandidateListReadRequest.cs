namespace Herring.Application.Abstractions.Data;

public sealed record CandidateListReadRequest(
    long RoundId,
    string? Status,
    string? Outcome,
    string? Query,
    string? Sort,
    bool IncludeScreenedOut,
    int Page,
    int PageSize);