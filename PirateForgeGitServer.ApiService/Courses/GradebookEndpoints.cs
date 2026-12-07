using System.Security.Claims;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Courses;

namespace PirateForgeGitServer.ApiService.Courses;

internal static class GradebookEndpoints
{
    public static IEndpointRouteBuilder MapGradebookEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        // GET /api/courses/{courseId}/gradebook
        // Optional query filters: ?assignmentId={guid}&studentId={guid}
        endpoints.MapGet(
                "/api/courses/{courseId:guid}/gradebook",
                async Task<IResult> (
                    Guid courseId,
                    Guid? assignmentId,
                    Guid? studentId,
                    ClaimsPrincipal principal,
                    CourseGradebookService gradebookService,
                    CancellationToken cancellationToken) =>
                {
                    var result = await gradebookService.GetAsync(
                        courseId,
                        GetUserId(principal),
                        principal.IsInRole(ApplicationRoles.Administrator),
                        assignmentId,
                        studentId,
                        cancellationToken);
                    return result.Access switch
                    {
                        CourseGradebookAccess.Success => TypedResults.Ok(
                            ToResponse(result)),
                        CourseGradebookAccess.Forbidden => TypedResults.Forbid(),
                        _ => TypedResults.NotFound(),
                    };
                })
            .WithTags("Gradebook")
            .RequireAuthorization();

        return endpoints;
    }

    private static CourseGradebookResponse ToResponse(
        CourseGradebookResult result) =>
        new(
            result.CourseId,
            result.CourseCode,
            result.CourseName,
            result.Assignments
                .Select(assignment => new GradebookAssignmentResponse(
                    assignment.AssignmentId,
                    assignment.Slug,
                    assignment.Title,
                    assignment.DueAt,
                    assignment.MaxScore,
                    assignment.GradedCount,
                    assignment.AveragePercentage))
                .ToArray(),
            result.Students
                .Select(student => new GradebookStudentResponse(
                    student.StudentUserId,
                    student.StudentEmail,
                    student.StudentDisplayName,
                    student.Grades
                        .Select(grade => new GradebookGradeResponse(
                            grade.AssignmentId,
                            grade.Status,
                            grade.Score,
                            grade.MaxScore,
                            grade.GradedAt,
                            grade.SubmissionCount))
                        .ToArray(),
                    student.TotalScore,
                    student.TotalMaxScore,
                    student.OverallPercentage))
                .ToArray());

    private static Guid GetUserId(ClaimsPrincipal principal) =>
        Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException(
                "The user identifier is missing."));
}
