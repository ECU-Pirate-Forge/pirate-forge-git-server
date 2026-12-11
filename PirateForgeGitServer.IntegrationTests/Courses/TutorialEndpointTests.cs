using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PirateForgeGitServer.Contracts.Tutorial;

namespace PirateForgeGitServer.IntegrationTests.Courses;

public sealed class TutorialEndpointTests(ApiFactory factory)
    : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task AuthenticatedUserReceivesStructuredTutorialContent()
    {
        using var client = factory.CreateClient();
        using var anonymousResponse = await client.GetAsync("/api/tutorial");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        await AuthenticateAsync(client);
        using var response = await client.GetAsync("/api/tutorial");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var guide = await response.Content.ReadFromJsonAsync<TutorialGuideResponse>();

        Assert.NotNull(guide);
        Assert.Equal("Pirate Forge Tutorial", guide.Title);
        Assert.Contains(
            guide.Sections,
            section => section.Title == "Getting started");
        Assert.Contains(
            guide.Sections,
            section => section.Title == "Plan with the calendar");
        Assert.Contains(
            guide.Sections.SelectMany(section => section.Steps),
            step => step.Contains("highlighted date", StringComparison.Ordinal));
    }

    private static async Task AuthenticateAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                Email = ApiFactory.AdministratorEmail,
                Password = ApiFactory.AdministratorPassword,
            });
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            payload.GetProperty("accessToken").GetString());
    }
}
