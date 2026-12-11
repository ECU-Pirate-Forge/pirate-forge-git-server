namespace PirateForgeGitServer.Contracts.Courses;

/// <summary>
/// Assignment information needed by the student's calendar.
/// </summary>
/// <param name="Id">The assignment identifier.</param>
/// <param name="Title">The assignment title.</param>
/// <param name="CourseCode">The code of the course that owns the assignment.</param>
/// <param name="CourseName">The name of the course that owns the assignment.</param>
/// <param name="DueDate">The calendar date shown by the assignment's due date.</param>
public sealed record CalendarAssignmentResponse(
    Guid Id,
    string Title,
    string CourseCode,
    string CourseName,
    DateOnly DueDate);