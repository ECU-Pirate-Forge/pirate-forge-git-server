using Microsoft.EntityFrameworkCore;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.Infrastructure.Courses;

/// <summary>
/// Retrieves assignments that have not been submitted by an enrolled student.
/// </summary>
public sealed class PendingAssignmentService(
    IDbContextFactory<PirateForgeDbContext> dbContextFactory)
{
    /// <summary>
    /// Lists the student's pending assignments across all enrolled courses.
    /// </summary>
    /// <param name="studentUserId">The authenticated student's user identifier.</param>
    /// <param name="cancellationToken">A token used to cancel the query.</param>
    /// <returns>Pending assignments ordered by due date, with undated work last.</returns>
    public async Task<IReadOnlyList<PendingAssignmentView>> ListForStudentAsync(
        Guid studentUserId,
        CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(
            cancellationToken);

        var assignments = await context.Assignments
            .AsNoTracking()
            .Where(assignment => context.CourseMemberships.Any(membership =>
                membership.CourseId == assignment.CourseId
                && membership.UserId == studentUserId
                && membership.Role == ApplicationRoles.Student))
            .Where(assignment => !context.AssignmentSubmissionRuns.Any(run =>
                run.AssignmentId == assignment.Id
                && run.StudentUserId == studentUserId))
            .Select(assignment => new PendingAssignmentView(
                assignment.Id,
                assignment.Title,
                assignment.DueAt))
            .ToArrayAsync(cancellationToken);

        return assignments
            .OrderBy(assignment => assignment.DueAt is null)
            .ThenBy(assignment => assignment.DueAt)
            .ThenBy(assignment => assignment.Title)
            .ToArray();
    }
}

/// <summary>
/// Assignment fields needed to build a student's pending-assignment response.
/// </summary>
/// <param name="Id">The assignment identifier.</param>
/// <param name="Title">The assignment title.</param>
/// <param name="DueAt">The assignment due date, if one is set.</param>
public sealed record PendingAssignmentView(
    Guid Id,
    string Title,
    DateTimeOffset? DueAt);
