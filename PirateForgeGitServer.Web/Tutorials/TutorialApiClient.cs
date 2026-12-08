using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using PirateForgeGitServer.Contracts.Tutorial;
using PirateForgeGitServer.Web.Identity;

namespace PirateForgeGitServer.Web.Tutorials;

/// <summary>
/// Retrieves the platform tutorial guide from the API.
/// </summary>
public sealed class TutorialApiClient(
    HttpClient httpClient,
    IHttpContextAccessor httpContextAccessor)
{
    /// <summary>
    /// Retrieves the structured tutorial guide for the signed-in user.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the API request.</param>
    /// <returns>The tutorial guide returned by the API.</returns>
    /// <exception cref="InvalidOperationException">
    /// The API request is not associated with a signed-in web session or returns no guide.
    /// </exception>
    public async Task<TutorialGuideResponse> GetGuideAsync(
        CancellationToken cancellationToken = default)
    {
        var context = httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException(
                "Tutorial API calls require an active HTTP request.");
        var accessToken = await context.GetTokenAsync(
            WebAuthenticationDefaults.AuthenticationScheme,
            "access_token")
            ?? throw new InvalidOperationException(
                "The signed-in session does not contain an API access token.");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tutorial");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TutorialGuideResponse>(
                cancellationToken)
            ?? throw new InvalidOperationException(
                "The tutorial API returned an empty response.");
    }
}
