using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PirateForgeGitServer.Domain.Courses;
using PirateForgeGitServer.Infrastructure.Courses;
using PirateForgeGitServer.Infrastructure.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.UnitTests.Infrastructure;

public sealed class RubricPersistenceTests
{
    [Fact]
    public async Task SavesAndLoadsRubricWithMultipleCriteria()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PirateForgeDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var context = new PirateForgeDbContext(options))
        {
            await context.Database.MigrateAsync();

            var rubric = Rubric.Create("Final project", "Project grading criteria");
            rubric.AddCriterion("Implementation", 7.5m);
            rubric.AddCriterion("Tests", 2m);
            context.Rubrics.Add(rubric);

            await context.SaveChangesAsync();
        }

        await using (var context = new PirateForgeDbContext(options))
        {
            var rubric = await context.Rubrics
                .Include(value => value.Criteria)
                .SingleAsync();

            Assert.Equal(2, rubric.Criteria.Count);
            Assert.Contains(
                rubric.Criteria,
                value => value.Name == "Implementation" && value.Points == 7.5m);
            Assert.Contains(
                rubric.Criteria,
                value => value.Name == "Tests" && value.Points == 2m);
        }
    }

    [Fact]
    public async Task DatabaseRejectsNegativeCriterionPoints()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PirateForgeDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new PirateForgeDbContext(options);
        await context.Database.MigrateAsync();

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "Rubrics" ("RubricId", "Name")
            VALUES ('00000000-0000-0000-0000-000000000001', 'Test');
            """);

        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(
            () => context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "RubricCriteria"
                    ("RubricCriterionId", "RubricId", "Name", "Points")
                VALUES
                    ('00000000-0000-0000-0000-000000000002',
                     '00000000-0000-0000-0000-000000000001',
                     'Invalid', -1);
                """));
    }

    [Fact]
    public async Task AssignmentCanAttachNewRubricAndReuseIt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PirateForgeDbContext>()
            .UseSqlite(connection)
            .Options;
        var contextFactory = new TestDbContextFactory(options);
        var instructorId = Guid.NewGuid();

        await using (var context = contextFactory.CreateDbContext())
        {
            await context.Database.MigrateAsync();
            context.Users.Add(new PirateForgeUser
            {
                Id = instructorId,
                UserName = "instructor@example.edu",
                NormalizedUserName = "INSTRUCTOR@EXAMPLE.EDU",
                Email = "instructor@example.edu",
                NormalizedEmail = "INSTRUCTOR@EXAMPLE.EDU",
                EmailConfirmed = true,
                DisplayName = "Rubric Instructor",
            });
            context.Courses.Add(Course.Create(
                "RUBRIC1",
                "Rubric Course",
                instructorId,
                DateTimeOffset.UtcNow));
            await context.SaveChangesAsync();
        }

        Guid courseId;
        await using (var context = contextFactory.CreateDbContext())
        {
            courseId = await context.Courses
                .Select(value => value.Id)
                .SingleAsync();
        }

        var service = new CourseAssignmentService(
            contextFactory,
            TimeProvider.System);
        var rubric = Rubric.Create("Project rubric", "Reusable criteria");
        rubric.AddCriterion("Implementation", 7.5m);
        rubric.AddCriterion("Tests", 2.5m);

        var created = await service.CreateAsync(
            courseId,
            "project-one",
            "Project One",
            "Implement the project.",
            null,
            null,
            instructorId,
            isAdministrator: false,
            newRubric: rubric,
            cancellationToken: CancellationToken.None);
        var reused = await service.CreateAsync(
            courseId,
            "project-two",
            "Project Two",
            "Reuse project criteria.",
            null,
            null,
            instructorId,
            isAdministrator: false,
            rubricId: rubric.RubricId,
            cancellationToken: CancellationToken.None);

        Assert.Equal(CourseAssignmentAccess.Success, created.Access);
        Assert.Equal(CourseAssignmentAccess.Success, reused.Access);
        Assert.Equal(rubric.RubricId, created.Assignment!.Assignment.RubricId);
        Assert.Equal(rubric.RubricId, reused.Assignment!.Assignment.RubricId);

        await using var verifyContext = contextFactory.CreateDbContext();
        var persistedRubric = await verifyContext.Rubrics
            .Include(value => value.Criteria)
            .SingleAsync();
        Assert.Equal(2, persistedRubric.Criteria.Count);
        Assert.Equal(
            2,
            await verifyContext.Assignments.CountAsync(
                value => value.RubricId == rubric.RubricId));
    }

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
