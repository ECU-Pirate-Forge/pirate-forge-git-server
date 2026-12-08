using PirateForgeGitServer.Contracts.Tutorial;

namespace PirateForgeGitServer.ApiService.Tutorials;

internal static class TutorialEndpoints
{
    public static IEndpointRouteBuilder MapTutorialEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
                "/api/tutorial",
                () => TypedResults.Ok(new TutorialGuideResponse(
                    "Pirate Forge Tutorial",
                    [
                        new TutorialSectionResponse(
                            "Getting started",
                            "Activate your account if needed, then sign in to access your role's features.",
                            [
                                "Open the activation link if your account requires activation.",
                                "Sign in with your email address and password.",
                                "Use Sign out when you finish on a shared device.",
                            ]),
                        new TutorialSectionResponse(
                            "Courses and assignments",
                            "Course access and actions depend on your account and course roles.",
                            [
                                "Open Courses to find the courses available to your account.",
                                "Select a course to review its assignments, instructions, and due dates.",
                                "Instructors and administrators can manage courses and assignments where authorized.",
                            ]),
                        new TutorialSectionResponse(
                            "Plan with the calendar",
                            "The calendar gives you a month view of dated assignments.",
                            [
                                "Open Calendar from the left navigation.",
                                "Use Previous month and Next month to change the displayed month.",
                                "Select a highlighted date to see its assignments and course details.",
                                "The calendar uses the date shown by the assignment due-date value without converting time zones.",
                            ]),
                        new TutorialSectionResponse(
                            "Browse and work with repositories",
                            "Repositories contain course starter material and student assignment work.",
                            [
                                "Open Repositories to browse repositories available to your account.",
                                "Select a repository to inspect branches, files, and recent commits, or download an archive.",
                                "Use the repository's clone URL to work locally, then commit and push your changes.",
                            ]),
                        new TutorialSectionResponse(
                            "Use a personal access token with Git",
                            "Git authentication uses a personal access token instead of your website password.",
                            [
                                "Open Access tokens and create a token.",
                                "Copy the token when it is displayed; it is shown only once.",
                                "When Git prompts for credentials, use your account email as the username and the token as the password.",
                            ]),
                        new TutorialSectionResponse(
                            "Instructor and administrator tools",
                            "Additional course-management tools appear when your account has the required role.",
                            [
                                "Create and manage courses, assign course staff, and import student rosters where authorized.",
                                "Create repository templates, rubrics, and assignments from the appropriate course or management pages.",
                                "Review repository status, grading results, and course activity where your role permits.",
                            ]),
                    ])))
            .WithTags("Tutorial")
            .WithSummary("Retrieves structured Tutorial/Help content.")
            .RequireAuthorization();

        return endpoints;
    }
}
