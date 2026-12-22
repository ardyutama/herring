namespace Herring.Web.Api.Endpoints.Candidates;

internal sealed record UpdateReviewRequest(
    string? ReviewStatus,
    string? Notes);
