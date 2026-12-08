using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PirateForgeGitServer.Domain.Courses;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Courses;
using PirateForgeGitServer.Infrastructure.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.UnitTests.Infrastructure;

public sealed class CalendarAssignmentServiceTests
{
    [Fact]
    public async Task ListsDatedAssignmentsForStudentsAndInstructorsUsingDueDateClockDate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PirateForgeDbContext>()
            .UseSqlite(connection)
            .Options;
        var contextFactory = new TestDbContextFactory(options);
        var instructorId = Guid.NewGuid();
        var otherInstructorId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var otherStudentId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var dueAt = new DateTimeOffset(
            2026,
            12,
            20,
            23,
            59,
            0,
            TimeSpan.FromHours(-8));

        await using (var context = contextFactory.CreateDbContext())
        {
            await context.Database.MigrateAsync();
            context.Users.AddRange(
                CreateUser(instructorId, "instructor@example.edu"),
                CreateUser(otherInstructorId, "other-instructor@example.edu"),
                CreateUser(studentId, "student@example.edu"),
                CreateUser(otherStudentId, "other-student@example.edu"));

            var course = Course.Create(
                "CS101",
                "Introduction to Computer Science",
                instructorId,
                createdAt);
            course.EnrollStudent(studentId, createdAt);
            var otherCourse = Course.Create(
                "MATH101",
                "Calculus",
                instructorId,
                createdAt);
            otherCourse.EnrollStudent(otherStudentId, createdAt);
            var teachingAssistantCourse = Course.Create(
                "TA101",
                "Teaching Assistant Course",
                otherInstructorId,
                createdAt);
            teachingAssistantCourse.AddStaff(
                instructorId,
                ApplicationRoles.TeachingAssistant,
                createdAt);
            var studentCourse = Course.Create(
                "STU101",
                "Student Course",
                otherInstructorId,
                createdAt);
            studentCourse.EnrollStudent(instructorId, createdAt);
            context.Courses.AddRange(
                course,
                otherCourse,
                teachingAssistantCourse,
                studentCourse);

            context.Assignments.AddRange(
                Assignment.Create(
                    course.Id,
                    "project-one",
                    "Project One",
                    "First project.",
                    null,
                    dueAt,
                    instructorId,
                    createdAt),
                Assignment.Create(
                    course.Id,
                    "quiz-two",
                    "Quiz Two",
                    "Second assessment.",
                    null,
                    dueAt.AddHours(-1),
                    instructorId,
                    createdAt),
                Assignment.Create(
                    course.Id,
                    "undated",
                    "Undated Work",
                    "No due date.",
                    null,
                    null,
                    instructorId,
                    createdAt),
                Assignment.Create(
                    otherCourse.Id,
                    "other-course",
                    "Other Course Work",
                    "Not assigned to this student.",
                    null,
                    dueAt,
                    instructorId,
                    createdAt),
                Assignment.Create(
                    teachingAssistantCourse.Id,
                    "ta-course-work",
                    "TA Course Work",
                    "Not assigned as an instructor.",
                    null,
                    dueAt,
                    otherInstructorId,
                    createdAt),
                Assignment.Create(
                    studentCourse.Id,
                    "student-course-work",
                    "Student Course Work",
                    "Not assigned as an instructor.",
                    null,
                    dueAt,
                    otherInstructorId,
                    createdAt));

            await context.SaveChangesAsync();
        }

        var service = new CalendarAssignmentService(contextFactory);
        var assignments = await service.ListForUserAsync(
            studentId,
            ApplicationRoles.Student,
            CancellationToken.None);

        Assert.Equal(2, assignments.Count);
        Assert.Collection(
            assignments,
            assignment => Assert.Equal("Project One", assignment.Title),
            assignment => Assert.Equal("Quiz Two", assignment.Title));
        Assert.All(
            assignments,
            assignment => Assert.Equal(
                new DateOnly(2026, 12, 20),
                assignment.DueDate));
        Assert.All(
            assignments,
            assignment => Assert.Equal("CS101", assignment.CourseCode));
        Assert.All(
            assignments,
            assignment => Assert.Equal(
                "Introduction to Computer Science",
                assignment.CourseName));

        var instructorAssignments = await service.ListForUserAsync(
            instructorId,
            ApplicationRoles.Instructor,
            CancellationToken.None);

        Assert.Equal(3, instructorAssignments.Count);
        Assert.Collection(
            instructorAssignments,
            assignment => Assert.Equal("Project One", assignment.Title),
            assignment => Assert.Equal("Quiz Two", assignment.Title),
            assignment => Assert.Equal("Other Course Work", assignment.Title));
        Assert.All(
            instructorAssignments,
            assignment => Assert.Equal(
                new DateOnly(2026, 12, 20),
                assignment.DueDate));

        var administratorAssignments = await service.ListForUserAsync(
            instructorId,
            courseRole: null,
            cancellationToken: CancellationToken.None);

        Assert.Equal(5, administratorAssignments.Count);
        Assert.Collection(
            administratorAssignments,
            assignment => Assert.Equal("Project One", assignment.Title),
            assignment => Assert.Equal("Quiz Two", assignment.Title),
            assignment => Assert.Equal("Other Course Work", assignment.Title),
            assignment => Assert.Equal("Student Course Work", assignment.Title),
            assignment => Assert.Equal("TA Course Work", assignment.Title));
        Assert.All(
            administratorAssignments,
            assignment => Assert.Equal(
                new DateOnly(2026, 12, 20),
                assignment.DueDate));
    }

    private static PirateForgeUser CreateUser(Guid id, string email) =>
        new()
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            DisplayName = email,
        };

    private sealed class TestDbContextFactory(
        DbContextOptions<PirateForgeDbContext> options)
        : IDbContextFactory<PirateForgeDbContext>
    {
        public PirateForgeDbContext CreateDbContext() => new(options);

        public Task<PirateForgeDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
