namespace PirateForgeGitServer.Domain.Courses;

/// <summary>
/// Describes one criterion and its point value within a rubric.
/// </summary>
public sealed class RubricCriterion
{
    /// <summary>
    /// The maximum length of a criterion name.
    /// </summary>
    public const int MaxNameLength = 200;

    private RubricCriterion()
    {
    }

    /// <summary>
    /// Gets the criterion identifier.
    /// </summary>
    public Guid RubricCriterionId { get; private set; }

    /// <summary>
    /// Gets the identifier of the rubric that owns this criterion.
    /// </summary>
    public Guid RubricId { get; private set; }

    /// <summary>
    /// Gets the owning rubric.
    /// </summary>
    public Rubric Rubric { get; private set; } = null!;

    /// <summary>
    /// Gets the criterion name.
    /// </summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the points awarded for this criterion.
    /// </summary>
    public decimal Points { get; private set; }

    internal static RubricCriterion Create(Rubric rubric, string name, decimal points)
    {
        ArgumentNullException.ThrowIfNull(rubric);

        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
        {
            throw new ArgumentException(
                $"A criterion name between 1 and {MaxNameLength} characters is required.",
                nameof(name));
        }

        if (points < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(points),
                points,
                "Criterion points cannot be negative.");
        }

        return new RubricCriterion
        {
            RubricCriterionId = Guid.NewGuid(),
            RubricId = rubric.RubricId,
            Rubric = rubric,
            Name = name.Trim(),
            Points = points,
        };
    }
}
