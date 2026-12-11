using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using PirateForgeGitServer.Contracts.Courses;
using PirateForgeGitServer.Web.Identity;

namespace PirateForgeGitServer.Web.Gradebook;

/// <summary>
/// Calls the API service's gradebook endpoint on behalf of the signed-in user.
/// </summary>
public sealed class GradebookApiClient(
    HttpClient httpClient,
    IHttpContextAccessor httpContextAccessor)
{
    public async Task<GradebookLoadResult> GetGradebookAsync(
        Guid courseId,
        Guid? assignmentId = null,
        Guid? studentId = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (assignmentId is { } assignment)
        {
            query.Add($"assignmentId={assignment}");
        }

        if (studentId is { } student)
        {
            query.Add($"studentId={student}");
        }

        var requestUri = $"/api/courses/{courseId}/gradebook"
            + (query.Count == 0 ? string.Empty : "?" + string.Join('&', query));

        var context = httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException(
                "Gradebook API calls require an active HTTP request.");
        var accessToken = await context.GetTokenAsync(
            WebAuthenticationDefaults.AuthenticationScheme,
            "access_token")
            ?? throw new InvalidOperationException(
                "The signed-in session does not contain an API access token.");
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            return new(GradebookLoadStatus.Forbidden, null);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new(GradebookLoadStatus.NotFound, null);
        }

        response.EnsureSuccessStatusCode();
        var gradebook = await response.Content
            .ReadFromJsonAsync<CourseGradebookResponse>(cancellationToken)
            ?? throw new InvalidOperationException(
                "The gradebook API returned an empty response.");
        return new(GradebookLoadStatus.Success, gradebook);
    }
}

public enum GradebookLoadStatus
{
    Success,
    NotFound,
    Forbidden,
}

public sealed record GradebookLoadResult(
    GradebookLoadStatus Status,
    CourseGradebookResponse? Gradebook);
