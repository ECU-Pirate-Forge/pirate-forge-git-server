namespace PirateForgeGitServer.Contracts.Courses;

/// <summary>
/// Describes a reusable grading rubric and its criteria.
/// </summary>
/// <param name="RubricId">The identifier of the rubric.</param>
/// <param name="Name">The rubric name.</param>
/// <param name="Description">The optional rubric description.</param>
/// <param name="Criteria">The rubric criteria and their point values.</param>
public sealed record RubricResponse(
    Guid RubricId,
    string Name,
    string? Description,
    IReadOnlyList<RubricCriterionResponse> Criteria);

/// <summary>
/// Describes a criterion and its awarded points.
/// </summary>
/// <param name="Name">The criterion name.</param>
/// <param name="Points">The points awarded for the criterion.</param>
public sealed record RubricCriterionResponse(string Name, decimal Points);
