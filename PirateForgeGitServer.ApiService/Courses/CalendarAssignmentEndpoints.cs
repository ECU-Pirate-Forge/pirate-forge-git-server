using System.Security.Claims;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Courses;

namespace PirateForgeGitServer.ApiService.Courses;

internal static class CalendarAssignmentEndpoints
{
    public static IEndpointRouteBuilder MapCalendarAssignmentEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
                "/api/assignments/calendar",
                async Task<IResult> (
                    ClaimsPrincipal principal,
                    CalendarAssignmentService assignmentService,
                    CancellationToken cancellationToken) =>
                {
                    var userId = Guid.Parse(
                        principal.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? throw new InvalidOperationException(
                            "The user identifier is missing."));
                    string? courseRole;
                    if (principal.IsInRole(ApplicationRoles.Administrator))
                    {
                        courseRole = null;
                    }
                    else if (principal.IsInRole(ApplicationRoles.Instructor))
                    {
                        courseRole = ApplicationRoles.Instructor;
                    }
                    else
                    {
                        courseRole = ApplicationRoles.Student;
                    }

                    var assignments = await assignmentService.ListForUserAsync(
                        userId,
                        courseRole,
                        cancellationToken);

                    return TypedResults.Ok(assignments
                        .Select(assignment => new CalendarAssignmentResponse(
                            assignment.Id,
                            assignment.Title,
                            assignment.CourseCode,
                            assignment.CourseName,
                            assignment.DueDate))
                        .ToArray());
                })
            .WithTags("Assignments")
            .WithSummary(
                "Lists due-dated assignments from the current user's courses.")
            .RequireAuthorization(policy =>
                policy.RequireRole(
                    ApplicationRoles.Student,
                    ApplicationRoles.Instructor,
                    ApplicationRoles.Administrator));

        return endpoints;
    }
}