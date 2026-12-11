namespace PirateForgeGitServer.Contracts.Courses;

/// <summary>
/// Describes a rubric to create while creating an assignment.
/// </summary>
/// <param name="Name">The rubric name.</param>
/// <param name="Description">An optional rubric description.</param>
/// <param name="Criteria">The criteria and point values in the rubric.</param>
public sealed record CreateRubricRequest(
    string Name,
    string? Description,
    IReadOnlyList<CreateRubricCriterionRequest> Criteria);

/// <summary>
/// Describes one rubric criterion to create.
/// </summary>
/// <param name="Name">The descriptive criterion name.</param>
/// <param name="Points">The non-negative points awarded for the criterion.</param>
public sealed record CreateRubricCriterionRequest(string Name, decimal Points);
