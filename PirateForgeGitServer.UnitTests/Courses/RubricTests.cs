using PirateForgeGitServer.Domain.Courses;

namespace PirateForgeGitServer.UnitTests.Courses;

public sealed class RubricTests
{
    [Fact]
    public void CreateNormalizesRubricMetadata()
    {
        var rubric = Rubric.Create("  Final project  ", "  Evaluate the project.  ");

        Assert.NotEqual(Guid.Empty, rubric.RubricId);
        Assert.Equal("Final project", rubric.Name);
        Assert.Equal("Evaluate the project.", rubric.Description);
        Assert.Empty(rubric.Criteria);
    }

    [Fact]
    public void AddCriterionAssociatesMultipleNamedPointValuesWithRubric()
    {
        var rubric = Rubric.Create("Final project");

        var implementation = rubric.AddCriterion("Implementation", 7.5m);
        var tests = rubric.AddCriterion("Tests", 0m);

        Assert.Equal(2, rubric.Criteria.Count);
        Assert.Equal(rubric.RubricId, implementation.RubricId);
        Assert.Same(rubric, implementation.Rubric);
        Assert.Equal("Implementation", implementation.Name);
        Assert.Equal(7.5m, implementation.Points);
        Assert.Equal(0m, tests.Points);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void CreateRejectsBlankRubricName(string name)
    {
        Assert.Throws<ArgumentException>(() => Rubric.Create(name));
    }

    [Fact]
    public void AddCriterionRejectsBlankNameAndNegativePoints()
    {
        var rubric = Rubric.Create("Final project");

        Assert.Throws<ArgumentException>(() => rubric.AddCriterion(" ", 1m));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => rubric.AddCriterion("Implementation", -0.01m));
        Assert.Empty(rubric.Criteria);
    }
}
