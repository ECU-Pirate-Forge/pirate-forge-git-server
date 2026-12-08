using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Domain.Courses;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.IntegrationTests.Courses;

public sealed class CalendarAssignmentEndpointTests(ApiFactory factory)
    : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task StudentReceivesAllDatedAssignmentsWithTheConfiguredDueDate()
    {
        using var client = factory.CreateClient();
        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);
        var administrator = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        var administratorId = administrator.GetProperty("id").GetGuid();
        var student = await CreateActivatedUserAsync(client, ApplicationRoles.Student);
        var instructor = await CreateActivatedUserAsync(
            client,
            ApplicationRoles.Instructor);

        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);
        var courseCode = $"CAL{Guid.NewGuid():N}"[..20];
        using var courseResponse = await client.PostAsJsonAsync(
            "/api/courses",
            new
            {
                Code = courseCode,
                Name = "Calendar Course",
            });
        courseResponse.EnsureSuccessStatusCode();
        var course = await courseResponse.Content.ReadFromJsonAsync<JsonElement>();
        var courseId = course.GetProperty("id").GetGuid();
        var createdAt = DateTimeOffset.UtcNow;
        var dueAt = new DateTimeOffset(
            2030,
            12,
            20,
            23,
            59,
            0,
            TimeSpan.FromHours(-8));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<PirateForgeDbContext>();
            var storedCourse = await context.Courses.SingleAsync(
                value => value.Id == courseId);
            storedCourse.EnrollStudent(student.Id, createdAt);
            storedCourse.AddStaff(
                instructor.Id,
                ApplicationRoles.Instructor,
                createdAt);
            context.Assignments.AddRange(
                Assignment.Create(
                    courseId,
                    "project-one",
                    "Project One",
                    "First project.",
                    null,
                    dueAt,
                    administratorId,
                    createdAt),
                Assignment.Create(
                    courseId,
                    "undated",
                    "Undated Work",
                    "No due date.",
                    null,
                    null,
                    administratorId,
                    createdAt));
            await context.SaveChangesAsync();
        }

        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);
        using var administratorResponse = await client.GetAsync(
            "/api/assignments/calendar");
        Assert.Equal(HttpStatusCode.OK, administratorResponse.StatusCode);
        var administratorAssignments = await administratorResponse.Content
            .ReadFromJsonAsync<IReadOnlyList<CalendarAssignmentResponse>>();
        var administratorAssignment = Assert.Single(administratorAssignments!);
        Assert.Equal("Project One", administratorAssignment.Title);
        Assert.Equal("Calendar Course", administratorAssignment.CourseName);

        await AuthenticateAsync(client, instructor.Email, instructor.Password);
        using var instructorResponse = await client.GetAsync(
            "/api/assignments/calendar");
        Assert.Equal(HttpStatusCode.OK, instructorResponse.StatusCode);
        var instructorAssignments = await instructorResponse.Content
            .ReadFromJsonAsync<IReadOnlyList<CalendarAssignmentResponse>>();
        var instructorAssignment = Assert.Single(instructorAssignments!);
        Assert.Equal("Project One", instructorAssignment.Title);
        Assert.Equal("Calendar Course", instructorAssignment.CourseName);

        await AuthenticateAsync(client, student.Email, student.Password);
        using var response = await client.GetAsync("/api/assignments/calendar");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var assignments = await response.Content
            .ReadFromJsonAsync<IReadOnlyList<CalendarAssignmentResponse>>();
        var assignment = Assert.Single(assignments!);
        Assert.Equal("Project One", assignment.Title);
        Assert.Equal(courseCode.ToUpperInvariant(), assignment.CourseCode);
        Assert.Equal("Calendar Course", assignment.CourseName);
        Assert.Equal(new DateOnly(2030, 12, 20), assignment.DueDate);

        client.DefaultRequestHeaders.Authorization = null;
        using var anonymousResponse = await client.GetAsync("/api/assignments/calendar");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    private static async Task<TestAccount> CreateActivatedUserAsync(
        HttpClient client,
        string role)
    {
        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.edu";
        const string password = "Calendar-Student-42!";
        using var createResponse = await client.PostAsJsonAsync(
            "/api/admin/users",
            new
            {
                Email = email,
                DisplayName = $"Calendar {role}",
                Role = role,
            });
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        using var tokenResponse = await client.PostAsync(
            $"/api/admin/users/{id}/activation-token",
            content: null);
        tokenResponse.EnsureSuccessStatusCode();
        var token = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>();

        client.DefaultRequestHeaders.Authorization = null;
        using var activateResponse = await client.PostAsJsonAsync(
            "/api/auth/activate",
            new
            {
                UserId = id,
                Token = token.GetProperty("token").GetString(),
                Password = password,
            });
        activateResponse.EnsureSuccessStatusCode();
        return new TestAccount(id, email, password);
    }

    private static async Task AuthenticateAsync(
        HttpClient client,
        string email,
        string password)
    {
        client.DefaultRequestHeaders.Authorization = null;
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Email = email, Password = password });
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            payload.GetProperty("accessToken").GetString());
    }

    private sealed record TestAccount(Guid Id, string Email, string Password);
}
