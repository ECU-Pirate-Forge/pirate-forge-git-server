namespace PirateForgeGitServer.Domain.Courses;

/// <summary>
/// Defines a named grading rubric and its criteria.
/// </summary>
public sealed class Rubric
{
    /// <summary>
    /// The maximum length of a rubric name.
    /// </summary>
    public const int MaxNameLength = 200;

    /// <summary>
    /// The maximum length of a rubric description.
    /// </summary>
    public const int MaxDescriptionLength = 4000;

    private readonly List<RubricCriterion> _criteria = [];

    private Rubric()
    {
    }

    /// <summary>
    /// Gets the rubric identifier.
    /// </summary>
    public Guid RubricId { get; private set; }

    /// <summary>
    /// Gets the rubric name.
    /// </summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the optional rubric description.
    /// </summary>
    public string? Description { get; private set; }

    /// <summary>
    /// Gets the criteria associated with this rubric.
    /// </summary>
    public IReadOnlyCollection<RubricCriterion> Criteria => _criteria;

    /// <summary>
    /// Creates a rubric with a required name and optional description.
    /// </summary>
    /// <param name="name">The rubric name.</param>
    /// <param name="description">An optional description of the rubric.</param>
    /// <returns>The created rubric.</returns>
    /// <exception cref="ArgumentException">
    /// The name is blank or longer than <see cref="MaxNameLength"/>, or the
    /// description is longer than <see cref="MaxDescriptionLength"/>.
    /// </exception>
    public static Rubric Create(string name, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
        {
            throw new ArgumentException(
                $"A rubric name between 1 and {MaxNameLength} characters is required.",
                nameof(name));
        }

        var normalizedDescription = string.IsNullOrWhiteSpace(description)
            ? null
            : description.Trim();
        if (normalizedDescription?.Length > MaxDescriptionLength)
        {
            throw new ArgumentException(
                $"A rubric description cannot exceed {MaxDescriptionLength} characters.",
                nameof(description));
        }

        return new Rubric
        {
            RubricId = Guid.NewGuid(),
            Name = name.Trim(),
            Description = normalizedDescription,
        };
    }

    /// <summary>
    /// Adds a criterion with a descriptive name and non-negative point value.
    /// </summary>
    /// <param name="name">The criterion name.</param>
    /// <param name="points">The points awarded for the criterion.</param>
    /// <returns>The added criterion.</returns>
    public RubricCriterion AddCriterion(string name, decimal points)
    {
        var criterion = RubricCriterion.Create(this, name, points);
        _criteria.Add(criterion);
        return criterion;
    }
}
