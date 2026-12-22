using System.Net;
using System.Net.Http.Json;
using System.Text;
using Xunit;

namespace Herring.Tests;

public sealed class SecurityBoundariesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Host_filtering_rejects_untrusted_host_headers_for_dns_rebinding_defense()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/vacancies");
        request.Headers.Host = "rebind.attacker.example:5086";

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("localhost:5173")]
    [InlineData("127.0.0.1:5086")]
    [InlineData("[::1]:5086")]
    public async Task Host_filtering_allows_loopback_hosts_and_sets_security_headers(string host)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/vacancies");
        request.Headers.Host = host;

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("same-origin", response.Headers.GetValues("Cross-Origin-Resource-Policy").Single());
    }

    [Theory]
    [InlineData("cross-site", "https://evil.example")]
    [InlineData("same-site", "https://sub.localhost:5173")]
    [InlineData("same-origin", "null")]
    [InlineData("same-origin", "https://evil.example")]
    [InlineData(null, "https://evil.example")]
    [InlineData(null, "null")]
    public async Task State_changing_requests_reject_cross_origin_browser_headers(
        string? secFetchSite,
        string? origin)
    {
        using var client = factory.CreateClient();
        var (vacancyLocation, roundId) = await CreateVacancyAsync(client);

        using var closeRequest = new HttpRequestMessage(HttpMethod.Post, $"{vacancyLocation}/close");
        closeRequest.Headers.Host = "localhost:5173";
        if (secFetchSite is not null)
        {
            closeRequest.Headers.Add("Sec-Fetch-Site", secFetchSite);
        }

        if (origin is not null)
        {
            closeRequest.Headers.Add("Origin", origin);
        }

        using var closeResponse = await client.SendAsync(closeRequest);
        Assert.Equal(HttpStatusCode.Forbidden, closeResponse.StatusCode);
        Assert.Equal("application/problem+json", closeResponse.Content.Headers.ContentType?.MediaType);

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("header\nrow\n")), "file", "responses.csv");
        using var importRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"{vacancyLocation}/rounds/{roundId}/candidates/import-form")
        {
            Content = form
        };
        importRequest.Headers.Host = "localhost:5173";
        if (secFetchSite is not null)
        {
            importRequest.Headers.Add("Sec-Fetch-Site", secFetchSite);
        }

        if (origin is not null)
        {
            importRequest.Headers.Add("Origin", origin);
        }

        using var importResponse = await client.SendAsync(importRequest);
        Assert.Equal(HttpStatusCode.Forbidden, importResponse.StatusCode);
    }

    [Fact]
    public async Task State_changing_requests_reject_cross_origin_referer_when_origin_and_fetch_site_are_absent()
    {
        using var client = factory.CreateClient();
        var (vacancyLocation, _) = await CreateVacancyAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{vacancyLocation}/close");
        request.Headers.Host = "localhost:5173";
        request.Headers.Add("Referer", "https://evil.example/csrf.html");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task State_changing_requests_allow_matching_same_origin_browser_headers()
    {
        using var client = factory.CreateClient();
        var (vacancyLocation, _) = await CreateVacancyAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{vacancyLocation}/close");
        request.Headers.Host = "localhost:5173";
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Sec-Fetch-Site", "same-origin");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<(string Location, long RoundId)> CreateVacancyAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/vacancies", new
        {
            title = "Security Test Role",
            openedOn = "2026-08-20",
            requirements = new[] { "SQL" }
        });
        response.EnsureSuccessStatusCode();
        var location = response.Headers.Location!.OriginalString;
        var vacancy = await response.Content.ReadFromJsonAsync<VacancyResponse>();
        Assert.NotNull(vacancy);
        return (location, Assert.Single(vacancy.Rounds).Id);
    }

    private sealed record VacancyResponse(long Id, IReadOnlyList<VacancyRoundResponse> Rounds);

    private sealed record VacancyRoundResponse(long Id);
}
