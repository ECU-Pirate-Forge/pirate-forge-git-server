namespace PirateForgeGitServer.Web.Assignments;

public sealed class CreateRepositoryTemplateForm
{
    public string Name { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;
}

public sealed class CreateAssignmentForm
{
    public string Slug { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string TemplateRepositoryId { get; set; } = string.Empty;

    public string DueAt { get; set; } = string.Empty;

    public string? RubricMode { get; set; } = "none";

    public string RubricId { get; set; } = string.Empty;

    public string RubricName { get; set; } = string.Empty;

    public string RubricDescription { get; set; } = string.Empty;

    public List<string> RubricCriterionNames { get; set; } = [];

    public List<string> RubricCriterionPoints { get; set; } = [];

    public bool IsGroupAssignment { get; set; }

    public string MinTeamSize { get; set; } = string.Empty;

    public string MaxTeamSize { get; set; } = string.Empty;

    public bool RequireTeamSelection { get; set; } = true;

    public bool AllowTeamChanges { get; set; }
}

public sealed class ProvisionAssignmentRepositoriesForm
{
}
