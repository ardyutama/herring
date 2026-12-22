namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed record UpdateDetailsRequest(
    string? FullName,
    string? ContactEmail,
    string? ContactPhone);
