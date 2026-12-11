using System.Security.Claims;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Infrastructure.Courses;

namespace PirateForgeGitServer.ApiService.Courses;

internal static class PendingAssignmentEndpoints
{
    /// <summary>
    /// Maps the endpoint for the authenticated student's pending assignments.
    /// </summary>
    public static IEndpointRouteBuilder MapPendingAssignmentEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
                "/api/assignments/pending",
                async Task<IResult> (
                    ClaimsPrincipal principal,
                    PendingAssignmentService assignmentService,
                    CancellationToken cancellationToken) =>
                {
                    var studentUserId = Guid.Parse(
                        principal.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? throw new InvalidOperationException(
                            "The user identifier is missing."));
                    var assignments = await assignmentService.ListForStudentAsync(
                        studentUserId,
                        cancellationToken);
                    return TypedResults.Ok(assignments
                        .Select(assignment => new PendingAssignmentResponse(
                            assignment.Id,
                            assignment.Title,
                            assignment.DueAt))
                        .ToArray());
                })
            .WithTags("Assignments")
            .WithSummary("Lists the current student's pending assignments.")
            .RequireAuthorization();

        return endpoints;
    }
}
