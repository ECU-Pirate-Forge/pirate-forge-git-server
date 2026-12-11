using Microsoft.EntityFrameworkCore;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.Infrastructure.Courses;

/// <summary>
/// Retrieves dated assignments from courses a user can access through membership.
/// </summary>
public sealed class CalendarAssignmentService(
    IDbContextFactory<PirateForgeDbContext> dbContextFactory)
{
    /// <summary>
    /// Lists assignments with due dates from the user's course memberships.
    /// </summary>
    /// <param name="userId">The authenticated user's identifier.</param>
    /// <param name="courseRole">
    /// The course membership role to filter by, or <see langword="null"/> for any role.
    /// </param>
    /// <param name="cancellationToken">A token used to cancel the query.</param>
    /// <returns>Assignments ordered by displayed due date and course.</returns>
    public async Task<IReadOnlyList<CalendarAssignmentView>> ListForUserAsync(
        Guid userId,
        string? courseRole,
        CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(
            cancellationToken);

        var assignmentQuery = context.Assignments
            .AsNoTracking()
            .Where(assignment => assignment.DueAt.HasValue);
        if (courseRole is null)
        {
            assignmentQuery = assignmentQuery.Where(assignment =>
                context.CourseMemberships.Any(membership =>
                    membership.CourseId == assignment.CourseId
                    && membership.UserId == userId));
        }
        else
        {
            assignmentQuery = assignmentQuery.Where(assignment =>
                context.CourseMemberships.Any(membership =>
                    membership.CourseId == assignment.CourseId
                    && membership.UserId == userId
                    && membership.Role == courseRole));
        }

        var assignments = await assignmentQuery
            .Join(
                context.Courses.AsNoTracking(),
                assignment => assignment.CourseId,
                course => course.Id,
                (assignment, course) => new
                {
                    assignment.Id,
                    assignment.Title,
                    DueAt = assignment.DueAt!.Value,
                    course.Code,
                    course.Name,
                })
            .ToArrayAsync(cancellationToken);

        return assignments
            .Select(assignment => new CalendarAssignmentView(
                assignment.Id,
                assignment.Title,
                assignment.Code,
                assignment.Name,
                DateOnly.FromDateTime(assignment.DueAt.DateTime)))
            .OrderBy(assignment => assignment.DueDate)
            .ThenBy(assignment => assignment.CourseCode)
            .ThenBy(assignment => assignment.Title)
            .ToArray();
    }
}

/// <summary>
/// Calendar fields for an assignment in a course accessible to the user.
/// </summary>
/// <param name="Id">The assignment identifier.</param>
/// <param name="Title">The assignment title.</param>
/// <param name="CourseCode">The code of the course that owns the assignment.</param>
/// <param name="CourseName">The name of the course that owns the assignment.</param>
/// <param name="DueDate">The date shown by the assignment's due date value.</param>
public sealed record CalendarAssignmentView(
    Guid Id,
    string Title,
    string CourseCode,
    string CourseName,
    DateOnly DueDate);