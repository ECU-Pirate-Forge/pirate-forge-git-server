using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Web.Components;
using PirateForgeGitServer.Web.Identity;
using PirateForgeGitServer.Web.Assignments;

namespace PirateForgeGitServer.IntegrationTests.Web;

public sealed class CalendarPageTests
{
    [Fact]
    public async Task StudentCalendarHighlightsDatesAndShowsCourseContext()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dueDate = new DateOnly(today.Year, today.Month, day: 1);
        using var factory = CreateFactory(dueDate);
        using var client = CreateClient(factory);
        await LoginAsync(client);

        using var response = await client.GetAsync("/calendar");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Assignment calendar", html, StringComparison.Ordinal);
        Assert.Contains("calendar-day-has-assignments", html, StringComparison.Ordinal);
        Assert.Contains(
            $"datetime=\"{dueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\"",
            html,
            StringComparison.Ordinal);
        Assert.Contains(
            $"aria-label=\"{dueDate.ToString("D", CultureInfo.CurrentCulture)}: 2 assignments due\"",
            html,
            StringComparison.Ordinal);

        var monthHeading = today.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
        Assert.Contains("id=\"calendar-heading\"", html, StringComparison.Ordinal);
        Assert.Contains(monthHeading, html, StringComparison.Ordinal);

        var sundayIndex = html.IndexOf("aria-label=\"Sunday\"", StringComparison.Ordinal);
        var mondayIndex = html.IndexOf("aria-label=\"Monday\"", StringComparison.Ordinal);
        Assert.True(sundayIndex >= 0 && sundayIndex < mondayIndex);

        Assert.Contains("Previous month", html, StringComparison.Ordinal);
        Assert.Contains("Next month", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstructorCanAccessCalendarPageFromTheSidebar()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dueDate = new DateOnly(today.Year, today.Month, day: 1);
        using var factory = CreateFactory(dueDate, "Instructor");
        using var client = CreateClient(factory);
        await LoginAsync(client);

        using var response = await client.GetAsync("/calendar");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Assignment calendar", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/calendar\"", html, StringComparison.Ordinal);
        Assert.Contains("calendar-day-has-assignments", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AdministratorCanAccessCalendarPageFromTheSidebar()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dueDate = new DateOnly(today.Year, today.Month, day: 1);
        using var factory = CreateFactory(dueDate, "Administrator");
        using var client = CreateClient(factory);
        await LoginAsync(client);

        using var response = await client.GetAsync("/calendar");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Assignment calendar", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/calendar\"", html, StringComparison.Ordinal);
        Assert.Contains("calendar-day-has-assignments", html, StringComparison.Ordinal);
    }

    private static WebApplicationFactory<App> CreateFactory(
        DateOnly dueDate,
        string role = "Student") =>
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
                                "pirate-forge-calendar-tests",
                                Guid.NewGuid().ToString("N")),
                        }));
                builder.ConfigureTestServices(services =>
                {
                    services.AddHttpClient<IdentityApiClient>(
                            client => client.BaseAddress =
                                new Uri("https://api.example.test"))
                        .ConfigurePrimaryHttpMessageHandler(
                            () => new CalendarApiHandler(dueDate, role));
                    services.AddHttpClient<AssignmentApiClient>(
                            client => client.BaseAddress =
                                new Uri("https://api.example.test"))
                        .ConfigurePrimaryHttpMessageHandler(
                            () => new CalendarApiHandler(dueDate, role));
                });
            });

    private static HttpClient CreateClient(WebApplicationFactory<App> factory) =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true,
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

    private sealed class CalendarApiHandler(DateOnly dueDate, string role)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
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
                    displayName = "Calendar User",
                    roles = new[] { role },
                }),
                ("GET", "/api/assignments/calendar") => JsonSerializer.Serialize(
                new[]
                {
                    new CalendarAssignmentResponse(
                        Guid.Parse("44444444-4444-4444-4444-444444444444"),
                        "Project One",
                        "CS101",
                        "Introduction to Computer Science",
                        dueDate),
                    new CalendarAssignmentResponse(
                        Guid.Parse("55555555-5555-5555-5555-555555555555"),
                        "Quiz Two",
                        "CS101",
                        "Introduction to Computer Science",
                        dueDate),
                }),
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
