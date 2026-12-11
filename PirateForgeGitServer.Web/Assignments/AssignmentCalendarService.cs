using PirateForgeGitServer.Contracts.Courses;

namespace PirateForgeGitServer.Web.Assignments;

/// <summary>
/// Loads and groups a student's calendar assignments by their displayed due date.
/// </summary>
public sealed class AssignmentCalendarService(AssignmentApiClient assignmentApiClient)
{
    /// <summary>
    /// Loads calendar assignments from the API and groups them by due date.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the request.</param>
    /// <returns>Assignments keyed by the date shown by each assignment's due date.</returns>
    public async Task<IReadOnlyDictionary<DateOnly, IReadOnlyList<CalendarAssignmentResponse>>>
        GetAssignmentsByDateAsync(CancellationToken cancellationToken = default)
    {
        var assignments = await assignmentApiClient.ListCalendarAssignmentsAsync(
            cancellationToken);
        return GroupByDueDate(assignments);
    }

    /// <summary>
    /// Groups calendar assignments by their date-only due date.
    /// </summary>
    /// <param name="assignments">Assignments returned by the calendar API.</param>
    /// <returns>An empty dictionary for no assignments, otherwise a date-keyed lookup.</returns>
    public static IReadOnlyDictionary<DateOnly, IReadOnlyList<CalendarAssignmentResponse>>
        GroupByDueDate(IEnumerable<CalendarAssignmentResponse> assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);

        return assignments
            .GroupBy(assignment => assignment.DueDate)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<CalendarAssignmentResponse>)group.ToArray());
    }
}