using System.Net;
using System.Text.Json;
using Xunit;

namespace Herring.Tests;

public sealed class OpenApiMetadataTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task OpenApi_document_uses_Herring_API_title()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var title = document.RootElement.GetProperty("info").GetProperty("title").GetString();
        Assert.Equal("Herring API", title);
    }

    [Fact]
    public async Task Scalar_api_reference_uses_Herring_API_title()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<title>Herring API</title>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Herring.Web.Api", html, StringComparison.Ordinal);
    }
}
