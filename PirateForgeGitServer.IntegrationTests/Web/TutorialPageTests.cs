using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PirateForgeGitServer.Contracts.Tutorial;
using PirateForgeGitServer.Web.Components;
using PirateForgeGitServer.Web.Identity;
using PirateForgeGitServer.Web.Tutorials;

namespace PirateForgeGitServer.IntegrationTests.Web;

public sealed class TutorialPageTests
{
    [Theory]
    [InlineData("Student")]
    [InlineData("Instructor")]
    [InlineData("Administrator")]
    [InlineData("TA")]
    public async Task SignedInUsersCanOpenTutorialFromTheHeader(string role)
    {
        using var factory = CreateFactory(role);
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true,
            });
        await LoginAsync(client);

        using var response = await client.GetAsync("/tutorial");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("href=\"/tutorial\"", html, StringComparison.Ordinal);
        Assert.Contains("Tutorial/Help", html, StringComparison.Ordinal);
        Assert.Contains("Pirate Forge Tutorial", html, StringComparison.Ordinal);
        Assert.Contains("Getting started", html, StringComparison.Ordinal);
        Assert.Contains("Activate your account", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnonymousUsersDoNotSeeTutorialLink()
    {
        using var factory = CreateFactory("Student");
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
            });

        using var response = await client.GetAsync("/login");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("Tutorial/Help", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TutorialPageShowsFriendlyErrorWhenGuideCannotBeLoaded()
    {
        using var factory = CreateFactory("Student", failTutorialRequest: true);
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true,
            });
        await LoginAsync(client);

        using var response = await client.GetAsync("/tutorial");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "The Tutorial/Help guide could not be loaded.",
            html,
            StringComparison.Ordinal);
    }

    private static WebApplicationFactory<App> CreateFactory(
        string role,
        bool failTutorialRequest = false) =>
        new WebApplicationFactory<App>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["PirateForge:Storage:RootPath"] = Path.Combine(
                                Path.GetTempPath(),
                                "pirate-forge-tutorial-tests",
                                Guid.NewGuid().ToString("N")),
                        }));
                builder.ConfigureTestServices(services =>
                {
                    services.AddHttpClient<IdentityApiClient>(
                            client => client.BaseAddress =
                                new Uri("https://api.example.test"))
                        .ConfigurePrimaryHttpMessageHandler(
                            () => new TutorialApiHandler(role, failTutorialRequest));
                    services.AddHttpClient<TutorialApiClient>(
                            client => client.BaseAddress =
                                new Uri("https://api.example.test"))
                        .ConfigurePrimaryHttpMessageHandler(
                            () => new TutorialApiHandler(role, failTutorialRequest));
                });
            });

    private static async Task LoginAsync(HttpClient client)
    {
        using var loginPage = await client.GetAsync("/login");
        var html = await loginPage.Content.ReadAsStringAsync();
        var antiforgeryToken = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")
            .Groups[1]
            .Value;
        using var response = await client.PostAsync(
            "/account/login",
            new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["Email"] = "student@example.edu",
                    ["Password"] = "Student-Account-42!",
                    ["__RequestVerificationToken"] = antiforgeryToken,
                }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private sealed class TutorialApiHandler(
        string role,
        bool failTutorialRequest)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (failTutorialRequest
                && request.Method == HttpMethod.Get
                && request.RequestUri?.AbsolutePath == "/api/tutorial")
            {
                return Task.FromResult(new HttpResponseMessage(
                    HttpStatusCode.ServiceUnavailable));
            }

            var json = (request.Method.Method, request.RequestUri?.AbsolutePath) switch
            {
                ("POST", "/api/auth/login") =>
                    """
                    {
                      "tokenType": "Bearer",
                      "accessToken": "access-token",
                      "expiresIn": 3600,
                      "refreshToken": "refresh-token"
                    }
                    """,
                ("GET", "/api/auth/me") => JsonSerializer.Serialize(new
                {
                    id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                    email = "student@example.edu",
                    displayName = "Tutorial User",
                    roles = new[] { role },
                }),
                ("GET", "/api/tutorial") => JsonSerializer.Serialize(
                    new TutorialGuideResponse(
                        "Pirate Forge Tutorial",
                        [
                            new TutorialSectionResponse(
                                "Getting started",
                                "Activate your account and sign in.",
                                ["Activate your account, then sign in."]),
                        ])),
                _ => throw new InvalidOperationException(
                    $"Unexpected API request: {request.Method} {request.RequestUri}"),
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }
}
