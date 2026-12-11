namespace PirateForgeGitServer.Contracts.Tutorial;

/// <summary>
/// Structured guide content returned by the tutorial API.
/// </summary>
/// <param name="Title">The guide title.</param>
/// <param name="Sections">The ordered guide sections.</param>
public sealed record TutorialGuideResponse(
    string Title,
    IReadOnlyList<TutorialSectionResponse> Sections);

/// <summary>
/// A tutorial section with a summary and ordered instructions.
/// </summary>
/// <param name="Title">The section title.</param>
/// <param name="Summary">A short description of the section.</param>
/// <param name="Steps">The ordered steps in the section.</param>
public sealed record TutorialSectionResponse(
    string Title,
    string Summary,
    IReadOnlyList<string> Steps);
