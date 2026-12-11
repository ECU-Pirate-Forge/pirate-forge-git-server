using Microsoft.EntityFrameworkCore;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.Infrastructure.Courses;

/// <summary>
/// Builds the instructor gradebook for a course: every enrolled student
/// against every assignment, using each student's most recent graded
/// submission run as their grade.
/// </summary>
public sealed class CourseGradebookService(
    IDbContextFactory<PirateForgeDbContext> dbContextFactory)
{
    public const string GradedStatus = "Graded";
    public const string InProgressStatus = "InProgress";
    public const string FailedStatus = "Failed";
    public const string NotSubmittedStatus = "NotSubmitted";

    public async Task<CourseGradebookResult> GetAsync(
        Guid courseId,
        Guid actingUserId,
        bool isAdministrator,
        Guid? assignmentFilter,
        Guid? studentFilter,
        CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(
            cancellationToken);
        var course = await context.Courses
            .AsNoTracking()
            .Where(value => value.Id == courseId)
            .Select(value => new { value.Id, value.Code, value.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (course is null)
        {
            return CourseGradebookResult.NotFound();
        }

        // Only administrators and the course's assigned instructors can see
        // grades for the whole class. TAs and students are forbidden, and
        // users with no relationship to the course cannot discover it.
        if (!isAdministrator)
        {
            var role = await context.CourseMemberships
                .AsNoTracking()
                .Where(value => value.CourseId == courseId
                    && value.UserId == actingUserId)
                .Select(value => value.Role)
                .SingleOrDefaultAsync(cancellationToken);
            if (role is null)
            {
                return CourseGradebookResult.NotFound();
            }

            if (role != ApplicationRoles.Instructor)
            {
                return CourseGradebookResult.Forbidden();
            }
        }

        var assignmentQuery = context.Assignments
            .AsNoTracking()
            .Where(value => value.CourseId == courseId);
        if (assignmentFilter is { } assignmentId)
        {
            assignmentQuery = assignmentQuery.Where(value => value.Id == assignmentId);
        }

        // DateTimeOffset ordering is done in memory because the SQLite
        // provider cannot translate ORDER BY on DateTimeOffset columns.
        var assignments = (await assignmentQuery
                .Select(value => new GradebookAssignmentRow(
                    value.Id,
                    value.Slug,
                    value.Title,
                    value.DueAt,
                    value.MaxScore,
                    value.CreatedAt))
                .ToListAsync(cancellationToken))
            .OrderBy(value => value.DueAt ?? DateTimeOffset.MaxValue)
            .ThenBy(value => value.CreatedAt)
            .ThenBy(value => value.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var studentQuery =
            from membership in context.CourseMemberships.AsNoTracking()
            join user in context.Users.AsNoTracking()
                on membership.UserId equals user.Id
            where membership.CourseId == courseId
                && membership.Role == ApplicationRoles.Student
                && (studentFilter == null || user.Id == studentFilter)
            select new GradebookStudentRow(
                user.Id,
                user.Email!,
                user.DisplayName);

        var students = (await studentQuery.ToListAsync(cancellationToken))
            .OrderBy(value => value.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(value => value.Email, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var assignmentIds = assignments.Select(value => value.Id).ToArray();
        var studentIds = students.Select(value => value.Id).ToArray();
        List<GradebookRunRow> runs = assignmentIds.Length == 0 || studentIds.Length == 0
            ? []
            : await context.AssignmentSubmissionRuns
                .AsNoTracking()
                .Where(value => assignmentIds.Contains(value.AssignmentId)
                    && studentIds.Contains(value.StudentUserId))
                .Select(value => new GradebookRunRow(
                    value.AssignmentId,
                    value.StudentUserId,
                    value.Status,
                    value.Score,
                    value.MaxScore,
                    value.CreatedAt,
                    value.CompletedAt))
                .ToListAsync(cancellationToken);
        var runsByCell = runs
            .GroupBy(value => (value.AssignmentId, value.StudentUserId))
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(value => value.CreatedAt)
                    .ToList());

        var studentViews = new List<GradebookStudentView>(students.Count);
        foreach (var student in students)
        {
            var grades = new List<GradebookGradeView>(assignments.Count);
            foreach (var assignment in assignments)
            {
                runsByCell.TryGetValue(
                    (assignment.Id, student.Id),
                    out var cellRuns);
                grades.Add(BuildGrade(assignment, cellRuns ?? []));
            }

            var graded = grades
                .Where(value => value.Status == GradedStatus)
                .ToList();
            var totalScore = graded.Sum(value => value.Score ?? 0);
            var totalMaxScore = graded.Sum(value => value.MaxScore);
            studentViews.Add(new GradebookStudentView(
                student.Id,
                student.Email,
                student.DisplayName,
                grades,
                totalScore,
                totalMaxScore,
                Percentage(totalScore, totalMaxScore)));
        }

        var assignmentViews = assignments
            .Select((assignment, index) =>
            {
                var graded = studentViews
                    .Select(value => value.Grades[index])
                    .Where(value => value.Status == GradedStatus)
                    .ToList();
                return new GradebookAssignmentView(
                    assignment.Id,
                    assignment.Slug,
                    assignment.Title,
                    assignment.DueAt,
                    assignment.MaxScore,
                    graded.Count,
                    graded.Count == 0
                        ? (decimal?)null
                        : Math.Round(
                            graded.Average(value =>
                                Percentage(value.Score ?? 0, value.MaxScore) ?? 0m),
                            1));
            })
            .ToList();

        return CourseGradebookResult.Success(
            course.Id,
            course.Code,
            course.Name,
            assignmentViews,
            studentViews);
    }

    private static GradebookGradeView BuildGrade(
        GradebookAssignmentRow assignment,
        IReadOnlyList<GradebookRunRow> runs)
    {
        if (runs.Count == 0)
        {
            return new GradebookGradeView(
                assignment.Id,
                NotSubmittedStatus,
                null,
                assignment.MaxScore,
                null,
                0);
        }

        // The grade is the most recent completed (scored) run. A newer run
        // that is still queued or that failed does not erase an earlier grade.
        var latestGraded = runs.FirstOrDefault(value =>
            value.Status is "Passed" or "NeedsReview");
        if (latestGraded is not null)
        {
            return new GradebookGradeView(
                assignment.Id,
                GradedStatus,
                latestGraded.Score,
                latestGraded.MaxScore > 0
                    ? latestGraded.MaxScore
                    : assignment.MaxScore,
                latestGraded.CompletedAt,
                runs.Count);
        }

        var latest = runs[0];
        return new GradebookGradeView(
            assignment.Id,
            latest.Status == "Failed" ? FailedStatus : InProgressStatus,
            null,
            assignment.MaxScore,
            null,
            runs.Count);
    }

    private static decimal? Percentage(int score, int maxScore) =>
        maxScore <= 0
            ? (decimal?)null
            : Math.Round(score * 100m / maxScore, 1);

    private sealed record GradebookAssignmentRow(
        Guid Id,
        string Slug,
        string Title,
        DateTimeOffset? DueAt,
        int MaxScore,
        DateTimeOffset CreatedAt);

    private sealed record GradebookStudentRow(
        Guid Id,
        string Email,
        string DisplayName);

    private sealed record GradebookRunRow(
        Guid AssignmentId,
        Guid StudentUserId,
        string Status,
        int Score,
        int MaxScore,
        DateTimeOffset CreatedAt,
        DateTimeOffset? CompletedAt);
}

public enum CourseGradebookAccess
{
    Success,
    NotFound,
    Forbidden,
}

public sealed record CourseGradebookResult(
    CourseGradebookAccess Access,
    Guid CourseId,
    string CourseCode,
    string CourseName,
    IReadOnlyList<GradebookAssignmentView> Assignments,
    IReadOnlyList<GradebookStudentView> Students)
{
    public static CourseGradebookResult Success(
        Guid courseId,
        string courseCode,
        string courseName,
        IReadOnlyList<GradebookAssignmentView> assignments,
        IReadOnlyList<GradebookStudentView> students) =>
        new(
            CourseGradebookAccess.Success,
            courseId,
            courseCode,
            courseName,
            assignments,
            students);

    public static CourseGradebookResult NotFound() =>
        Empty(CourseGradebookAccess.NotFound);

    public static CourseGradebookResult Forbidden() =>
        Empty(CourseGradebookAccess.Forbidden);

    private static CourseGradebookResult Empty(CourseGradebookAccess access) =>
        new(access, Guid.Empty, string.Empty, string.Empty, [], []);
}

public sealed record GradebookAssignmentView(
    Guid AssignmentId,
    string Slug,
    string Title,
    DateTimeOffset? DueAt,
    int MaxScore,
    int GradedCount,
    decimal? AveragePercentage);

public sealed record GradebookStudentView(
    Guid StudentUserId,
    string StudentEmail,
    string StudentDisplayName,
    IReadOnlyList<GradebookGradeView> Grades,
    int TotalScore,
    int TotalMaxScore,
    decimal? OverallPercentage);

public sealed record GradebookGradeView(
    Guid AssignmentId,
    string Status,
    int? Score,
    int MaxScore,
    DateTimeOffset? GradedAt,
    int SubmissionCount);
