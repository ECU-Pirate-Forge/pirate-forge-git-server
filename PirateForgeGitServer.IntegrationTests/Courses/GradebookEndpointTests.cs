using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Domain.Courses;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.IntegrationTests.Courses;

public sealed class GradebookEndpointTests(ApiFactory factory)
    : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task InstructorSeesEveryEnrolledStudentGradedAgainstEveryAssignment()
    {
        using var client = factory.CreateClient();
        var course = await CreateGradedCourseAsync(client);

        await AuthenticateAsync(client, course.Instructor.Email, course.Instructor.Password);
        using var response = await client.GetAsync(
            $"/api/courses/{course.CourseId}/gradebook");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var gradebook = await response.Content
            .ReadFromJsonAsync<CourseGradebookResponse>();
        Assert.NotNull(gradebook);
        Assert.Equal(course.CourseId, gradebook.CourseId);

        // Every enrolled student is listed (sorted by display name).
        Assert.Equal(2, gradebook.Students.Count);
        Assert.Equal("Alice Gradebook", gradebook.Students[0].StudentDisplayName);
        Assert.Equal("Bob Gradebook", gradebook.Students[1].StudentDisplayName);

        // Every assignment is a column and every student has a grade for each.
        Assert.Equal(2, gradebook.Assignments.Count);
        Assert.All(
            gradebook.Students,
            student => Assert.Equal(
                gradebook.Assignments.Select(value => value.AssignmentId),
                student.Grades.Select(value => value.AssignmentId)));

        var alice = gradebook.Students[0];
        var aliceProject1 = Grade(alice, course.Project1Id);
        Assert.Equal("Graded", aliceProject1.Status);
        Assert.Equal(90, aliceProject1.Score);
        Assert.Equal(100, aliceProject1.MaxScore);
        Assert.Equal(2, aliceProject1.SubmissionCount);

        // A newer run that is still queued does not hide the earlier grade.
        var aliceProject2 = Grade(alice, course.Project2Id);
        Assert.Equal("Graded", aliceProject2.Status);
        Assert.Equal(40, aliceProject2.Score);

        Assert.Equal(130, alice.TotalScore);
        Assert.Equal(200, alice.TotalMaxScore);
        Assert.Equal(65.0m, alice.OverallPercentage);

        var bob = gradebook.Students[1];
        Assert.Equal("Failed", Grade(bob, course.Project1Id).Status);
        Assert.Null(Grade(bob, course.Project1Id).Score);
        Assert.Equal("NotSubmitted", Grade(bob, course.Project2Id).Status);
        Assert.Null(bob.OverallPercentage);

        var project1 = gradebook.Assignments.Single(
            value => value.AssignmentId == course.Project1Id);
        Assert.Equal(1, project1.GradedCount);
        Assert.Equal(90.0m, project1.AveragePercentage);
    }

    [Fact]
    public async Task GradebookCanBeFilteredByAssignmentAndByStudent()
    {
        using var client = factory.CreateClient();
        var course = await CreateGradedCourseAsync(client);
        await AuthenticateAsync(client, course.Instructor.Email, course.Instructor.Password);

        var byAssignment = await client.GetFromJsonAsync<CourseGradebookResponse>(
            $"/api/courses/{course.CourseId}/gradebook?assignmentId={course.Project2Id}");
        Assert.NotNull(byAssignment);
        var onlyAssignment = Assert.Single(byAssignment.Assignments);
        Assert.Equal(course.Project2Id, onlyAssignment.AssignmentId);
        Assert.Equal(2, byAssignment.Students.Count);
        Assert.All(
            byAssignment.Students,
            student => Assert.Equal(
                course.Project2Id,
                Assert.Single(student.Grades).AssignmentId));

        var byStudent = await client.GetFromJsonAsync<CourseGradebookResponse>(
            $"/api/courses/{course.CourseId}/gradebook?studentId={course.Bob.Id}");
        Assert.NotNull(byStudent);
        var onlyStudent = Assert.Single(byStudent.Students);
        Assert.Equal(course.Bob.Id, onlyStudent.StudentUserId);
        Assert.Equal(2, onlyStudent.Grades.Count);

        var both = await client.GetFromJsonAsync<CourseGradebookResponse>(
            $"/api/courses/{course.CourseId}/gradebook"
            + $"?assignmentId={course.Project1Id}&studentId={course.Alice.Id}");
        Assert.NotNull(both);
        var cell = Assert.Single(Assert.Single(both.Students).Grades);
        Assert.Equal(90, cell.Score);
    }

    [Fact]
    public async Task OnlyCourseInstructorsAndAdministratorsCanViewTheGradebook()
    {
        using var client = factory.CreateClient();
        var course = await CreateGradedCourseAsync(client);
        var teachingAssistant = await CreateActivatedUserAsync(
            client,
            "TA",
            "Gradebook TA");
        var unrelatedInstructor = await CreateActivatedUserAsync(
            client,
            "Instructor",
            "Unrelated Gradebook Instructor");
        await AuthenticateAsync(client, course.Instructor.Email, course.Instructor.Password);
        using var staffResponse = await client.PostAsJsonAsync(
            $"/api/courses/{course.CourseId}/staff",
            new { UserId = teachingAssistant.Id, Role = "TA" });
        staffResponse.EnsureSuccessStatusCode();
        var url = $"/api/courses/{course.CourseId}/gradebook";

        await AuthenticateAsync(client, teachingAssistant.Email, teachingAssistant.Password);
        using var taResponse = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, taResponse.StatusCode);

        await AuthenticateAsync(client, course.Alice.Email, course.Alice.Password);
        using var studentResponse = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, studentResponse.StatusCode);

        await AuthenticateAsync(client, unrelatedInstructor.Email, unrelatedInstructor.Password);
        using var unrelatedResponse = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, unrelatedResponse.StatusCode);

        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);
        using var administratorResponse = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, administratorResponse.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        using var anonymousResponse = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    [Fact]
    public async Task UnknownCourseReturnsNotFound()
    {
        using var client = factory.CreateClient();
        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);

        using var response = await client.GetAsync(
            $"/api/courses/{Guid.NewGuid()}/gradebook");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static GradebookGradeResponse Grade(
        GradebookStudentResponse student,
        Guid assignmentId) =>
        student.Grades.Single(value => value.AssignmentId == assignmentId);

    /// <summary>
    /// Creates a course with two students and two assignments, then seeds
    /// grading runs directly in the database to simulate graded pushes:
    /// Alice: project-1 = 90/100 (after an earlier 70), project-2 = 40/100 (+ newer queued run)
    /// Bob:   project-1 = failed run, project-2 = no submission
    /// </summary>
    private async Task<GradedCourse> CreateGradedCourseAsync(HttpClient client)
    {
        var instructor = await CreateActivatedUserAsync(
            client,
            "Instructor",
            "Gradebook Instructor");
        var alice = await CreateActivatedUserAsync(client, "Student", "Alice Gradebook");
        var bob = await CreateActivatedUserAsync(client, "Student", "Bob Gradebook");
        await AuthenticateAsync(client, instructor.Email, instructor.Password);
        var courseId = await CreateCourseAsync(client);
        using var importResponse = await client.PostAsJsonAsync(
            $"/api/courses/{courseId}/roster/import",
            new
            {
                Csv = $"email,displayName\n{bob.Email},Bob Gradebook\n{alice.Email},Alice Gradebook",
            });
        importResponse.EnsureSuccessStatusCode();
        var project1Id = await CreateAssignmentAsync(client, courseId, "project-1", "Project 1");
        var project2Id = await CreateAssignmentAsync(client, courseId, "project-2", "Project 2");

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContextFactory = scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<PirateForgeDbContext>>();
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var repositories = await context.AssignmentRepositories
            .Where(value => value.AssignmentId == project1Id
                || value.AssignmentId == project2Id)
            .ToListAsync();
        Guid RepositoryFor(Guid assignmentId, Guid studentId) =>
            repositories.Single(value => value.AssignmentId == assignmentId
                && value.StudentUserId == studentId).RepositoryId;

        var start = DateTimeOffset.UtcNow.AddHours(-5);
        context.AssignmentSubmissionRuns.AddRange(
            GradedRun(project1Id, alice.Id, RepositoryFor(project1Id, alice.Id), start, 70),
            GradedRun(project1Id, alice.Id, RepositoryFor(project1Id, alice.Id), start.AddHours(1), 90),
            GradedRun(project2Id, alice.Id, RepositoryFor(project2Id, alice.Id), start.AddHours(2), 40),
            AssignmentSubmissionRun.Create(
                project2Id,
                alice.Id,
                RepositoryFor(project2Id, alice.Id),
                start.AddHours(3)),
            FailedRun(project1Id, bob.Id, RepositoryFor(project1Id, bob.Id), start.AddHours(1)));
        await context.SaveChangesAsync();

        return new GradedCourse(courseId, instructor, alice, bob, project1Id, project2Id);
    }

    private static AssignmentSubmissionRun GradedRun(
        Guid assignmentId,
        Guid studentId,
        Guid repositoryId,
        DateTimeOffset createdAt,
        int score)
    {
        var run = AssignmentSubmissionRun.Create(assignmentId, studentId, repositoryId, createdAt);
        run.Start("0123456789abcdef");
        run.Complete(score, 100, "Graded in test.", null, null);
        return run;
    }

    private static AssignmentSubmissionRun FailedRun(
        Guid assignmentId,
        Guid studentId,
        Guid repositoryId,
        DateTimeOffset createdAt)
    {
        var run = AssignmentSubmissionRun.Create(assignmentId, studentId, repositoryId, createdAt);
        run.Start("0123456789abcdef");
        run.Fail("Build failed in test.");
        return run;
    }

    private static async Task<Guid> CreateAssignmentAsync(
        HttpClient client,
        Guid courseId,
        string slug,
        string title)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/courses/{courseId}/assignments",
            new
            {
                Slug = slug,
                Title = title,
                Description = "",
                TemplateRepositoryId = (Guid?)null,
                DueAt = (DateTimeOffset?)null,
            });
        response.EnsureSuccessStatusCode();
        var assignment = await response.Content.ReadFromJsonAsync<JsonElement>();
        return assignment.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateCourseAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/courses",
            new
            {
                Code = $"GRD{Guid.NewGuid():N}"[..20],
                Name = "Gradebook Course",
            });
        response.EnsureSuccessStatusCode();
        var course = await response.Content.ReadFromJsonAsync<JsonElement>();
        return course.GetProperty("id").GetGuid();
    }

    private static async Task<TestAccount> CreateActivatedUserAsync(
        HttpClient client,
        string role,
        string displayName)
    {
        await AuthenticateAsync(
            client,
            ApiFactory.AdministratorEmail,
            ApiFactory.AdministratorPassword);
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.edu";
        const string password = "Course-Account-42!";
        using var createResponse = await client.PostAsJsonAsync(
            "/api/admin/users",
            new { Email = email, DisplayName = displayName, Role = role });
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

    private sealed record TestAccount(
        Guid Id,
        string Email,
        string Password);

    private sealed record GradedCourse(
        Guid CourseId,
        TestAccount Instructor,
        TestAccount Alice,
        TestAccount Bob,
        Guid Project1Id,
        Guid Project2Id);
}
