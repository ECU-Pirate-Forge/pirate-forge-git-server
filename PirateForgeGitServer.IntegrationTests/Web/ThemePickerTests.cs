using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using PirateForgeGitServer.Web.Components;

namespace PirateForgeGitServer.IntegrationTests.Web;

/// <summary>
/// Covers the theme selector: Match device (default), light, dark, and high-contrast.
/// </summary>
public sealed class ThemePickerTests
{
    [Fact]
    public async Task EveryPageHeaderOffersMatchDeviceLightDarkAndHighContrastThemes()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
            });

        // The login page uses the shared layout and needs no sign-in.
        using var response = await client.GetAsync("/login");
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        // The picker is in the header, labeled, with all three themes.
        Assert.Contains("data-theme-picker", html, StringComparison.Ordinal);
        Assert.Matches(
            new Regex("<label[^>]*for=\"theme-picker-select\"[^>]*>\\s*Theme\\s*</label>"),
            html);
        Assert.Contains(
            "<option value=\"system\">Match device</option>",
            html,
            StringComparison.Ordinal);
        Assert.Contains("<option value=\"light\">Light</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"dark\">Dark</option>", html, StringComparison.Ordinal);
        Assert.Contains(
            "<option value=\"high-contrast\">High contrast</option>",
            html,
            StringComparison.Ordinal);

        // The theme stylesheet and script are loaded, and the script runs in
        // <head> so the saved theme applies before the page is drawn.
        Assert.Matches(new Regex("href=\"[^\"]*themes(\\.[a-z0-9]+)?\\.css\""), html);
        var scriptMatch = Regex.Match(html, "src=\"[^\"]*theme(\\.[a-z0-9]+)?\\.js\"");
        Assert.True(scriptMatch.Success, "theme.js is not referenced by the page.");
        Assert.True(
            scriptMatch.Index < html.IndexOf("<body", StringComparison.OrdinalIgnoreCase),
            "theme.js must load in <head> so the theme applies before the page is drawn.");
    }

    [Fact]
    public void ThemeAssetsDefineEveryThemeAndRememberTheChoice()
    {
        var wwwroot = Path.Combine(
            FindSolutionRoot(),
            "PirateForgeGitServer.Web",
            "wwwroot");
        var styles = File.ReadAllText(Path.Combine(wwwroot, "themes.css"));
        var script = File.ReadAllText(Path.Combine(wwwroot, "theme.js"));

        Assert.Contains("html[data-theme=\"light\"]", styles, StringComparison.Ordinal);
        Assert.Contains("html[data-theme=\"dark\"]", styles, StringComparison.Ordinal);
        Assert.Contains("html[data-theme=\"high-contrast\"]", styles, StringComparison.Ordinal);

        Assert.Contains("\"light\", \"dark\", \"high-contrast\"", script, StringComparison.Ordinal);
        Assert.Contains("localStorage", script, StringComparison.Ordinal);

        // "Match device" follows the operating system settings and listens
        // for changes to them.
        Assert.Contains("\"system\"", script, StringComparison.Ordinal);
        Assert.Contains("prefers-color-scheme: dark", script, StringComparison.Ordinal);
        Assert.Contains("prefers-contrast: more", script, StringComparison.Ordinal);
        Assert.Contains("addEventListener(\"change\", onDeviceSettingChanged)", script, StringComparison.Ordinal);
        Assert.Contains("data-theme-picker", script, StringComparison.Ordinal);
    }

    private static WebApplicationFactory<App> CreateFactory() =>
        new WebApplicationFactory<App>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["PirateForge:Storage:RootPath"] = Path.Combine(
                                Path.GetTempPath(),
                                "pirate-forge-tests",
                                Guid.NewGuid().ToString("N")),
                        }));
            });

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PirateForgeGitServer.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the solution root.");
    }
}
