using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Web.Assignments;

namespace PirateForgeGitServer.UnitTests.Assignments;

public sealed class AssignmentCalendarServiceTests
{
    [Fact]
    public void GroupByDueDateSupportsMultipleAssignmentsOnTheSameDate()
    {
        var dueDate = new DateOnly(2026, 12, 20);
        var firstAssignment = new CalendarAssignmentResponse(
            Guid.NewGuid(),
            "Project One",
            "CS101",
            "Introduction to Computer Science",
            dueDate);
        var secondAssignment = new CalendarAssignmentResponse(
            Guid.NewGuid(),
            "Quiz Two",
            "CS202",
            "Data Structures",
            dueDate);
        var otherDateAssignment = new CalendarAssignmentResponse(
            Guid.NewGuid(),
            "Essay",
            "ENG101",
            "Composition",
            new DateOnly(2026, 12, 21));

        var grouped = AssignmentCalendarService.GroupByDueDate(
        [
            firstAssignment,
            secondAssignment,
            otherDateAssignment,
        ]);

        Assert.Equal(2, grouped.Count);
        Assert.Equal(
            [firstAssignment, secondAssignment],
            grouped[dueDate]);
        Assert.Equal(
            [otherDateAssignment],
            grouped[new DateOnly(2026, 12, 21)]);
    }

    [Fact]
    public void GroupByDueDateReturnsAnEmptyLookupWhenThereAreNoAssignments()
    {
        var grouped = AssignmentCalendarService.GroupByDueDate(
            Array.Empty<CalendarAssignmentResponse>());

        Assert.Empty(grouped);
    }
}