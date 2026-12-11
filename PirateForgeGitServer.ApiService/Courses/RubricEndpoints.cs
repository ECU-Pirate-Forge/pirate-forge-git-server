using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Domain.Courses;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure.Courses;

namespace PirateForgeGitServer.ApiService.Courses;

internal static class RubricEndpoints
{
    public static IEndpointRouteBuilder MapRubricEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGroup("/api/rubrics")
            .WithTags("Rubrics")
            .RequireAuthorization(AuthorizationPolicies.ManageCourses)
            .MapGet(
                "/",
                async Task<IResult> (
                    RubricService rubricService,
                    CancellationToken cancellationToken) =>
                {
                    var rubrics = await rubricService.ListAsync(cancellationToken);
                    return TypedResults.Ok(rubrics.Select(ToResponse).ToArray());
                });

        return endpoints;
    }

    private static RubricResponse ToResponse(Rubric rubric) =>
        new(
            rubric.RubricId,
            rubric.Name,
            rubric.Description,
            rubric.Criteria
                .OrderBy(value => value.Name)
                .Select(value => new RubricCriterionResponse(
                    value.Name,
                    value.Points))
                .ToArray());
}
