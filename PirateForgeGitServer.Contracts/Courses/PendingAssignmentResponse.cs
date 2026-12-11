namespace PirateForgeGitServer.Contracts.Courses;

/// <summary>
/// Represents an assignment that has not been submitted by the current student.
/// </summary>
/// <param name="Id">The assignment identifier.</param>
/// <param name="Title">The assignment title.</param>
/// <param name="DueAt">The assignment due date, if one is set.</param>
public sealed record PendingAssignmentResponse(
    Guid Id,
    string Title,
    DateTimeOffset? DueAt);
