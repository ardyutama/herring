namespace Herring.Application.Features.Candidates.Import;

public sealed record ImportCandidateFile(
    string? FileName,
    string? ContentType,
    long Length,
    Stream Content);
