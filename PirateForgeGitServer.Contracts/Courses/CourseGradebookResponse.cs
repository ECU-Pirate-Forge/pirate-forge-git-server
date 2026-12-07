namespace PirateForgeGitServer.Contracts.Courses;

/// <summary>
/// The instructor gradebook for one course: every enrolled student and
/// their grade for every assignment in the course.
/// </summary>
public sealed record CourseGradebookResponse(
    Guid CourseId,
    string CourseCode,
    string CourseName,
    IReadOnlyList<GradebookAssignmentResponse> Assignments,
    IReadOnlyList<GradebookStudentResponse> Students);

/// <summary>
/// A gradebook column (one assignment) with summary statistics.
/// </summary>
public sealed record GradebookAssignmentResponse(
    Guid AssignmentId,
    string Slug,
    string Title,
    DateTimeOffset? DueAt,
    int MaxScore,
    int GradedCount,
    decimal? AveragePercentage);

/// <summary>
/// A gradebook row (one enrolled student) with a grade for every assignment.
/// </summary>
public sealed record GradebookStudentResponse(
    Guid StudentUserId,
    string StudentEmail,
    string StudentDisplayName,
    IReadOnlyList<GradebookGradeResponse> Grades,
    int TotalScore,
    int TotalMaxScore,
    decimal? OverallPercentage);

/// <summary>
/// One gradebook cell. <see cref="Status"/> is one of
/// <c>Graded</c>, <c>InProgress</c>, <c>Failed</c>, or <c>NotSubmitted</c>.
/// </summary>
public sealed record GradebookGradeResponse(
    Guid AssignmentId,
    string Status,
    int? Score,
    int MaxScore,
    DateTimeOffset? GradedAt,
    int SubmissionCount);
