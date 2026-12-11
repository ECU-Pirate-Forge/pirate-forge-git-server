using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PirateForgeGitServer.Domain.Identity;
using PirateForgeGitServer.Infrastructure;
using PirateForgeGitServer.Infrastructure.Identity;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.IntegrationTests.Identity;

/// <summary>
/// Reproduces a first start on a brand-new database, where the Worker
/// (which runs migrations) and the API start at the same time and both run
/// the identity bootstrap.
/// </summary>
public sealed class IdentityBootstrapRaceTests
{
    private const string AdminEmail = "race-admin@example.edu";

    [Fact]
    public async Task WorkerAndApiCanStartTogetherOnAFreshDatabase()
    {
        // Repeat a few times because a race does not happen on every run.
        for (var run = 0; run < 3; run++)
        {
            var storageRoot = Path.Combine(
                Path.GetTempPath(),
                $"pirate-forge-race-{Guid.NewGuid():N}");
            try
            {
                using var worker = BuildHost(storageRoot, runDatabaseMigrations: true);
                using var api = BuildHost(storageRoot, runDatabaseMigrations: false);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));

                // Before the fix, one of these threw "no such table" or a
                // UNIQUE constraint failure and the process crashed.
                await Task.WhenAll(
                    worker.StartAsync(timeout.Token),
                    api.StartAsync(timeout.Token));

                await using (var scope = worker.Services.CreateAsyncScope())
                {
                    var userManager = scope.ServiceProvider
                        .GetRequiredService<UserManager<PirateForgeUser>>();
                    var admin = await userManager.FindByEmailAsync(AdminEmail);
                    Assert.NotNull(admin);
                    Assert.True(await userManager.IsInRoleAsync(
                        admin,
                        ApplicationRoles.Administrator));

                    var context = scope.ServiceProvider
                        .GetRequiredService<PirateForgeDbContext>();
                    Assert.Equal(
                        1,
                        await context.Users.CountAsync(value => value.Email == AdminEmail));
                    Assert.Equal(
                        ApplicationRoles.All.Count,
                        await context.Roles.CountAsync());
                }

                await Task.WhenAll(worker.StopAsync(), api.StopAsync());
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try
                {
                    if (Directory.Exists(storageRoot))
                    {
                        Directory.Delete(storageRoot, recursive: true);
                    }
                }
                catch (IOException)
                {
                    // Best-effort cleanup of the temporary test folder.
                }
            }
        }
    }

    private static IHost BuildHost(string storageRoot, bool runDatabaseMigrations)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["PirateForge:Storage:RootPath"] = storageRoot,
                ["PirateForge:BootstrapAdmin:Email"] = AdminEmail,
                ["PirateForge:BootstrapAdmin:Password"] = "Race-Condition-42!",
                ["PirateForge:BootstrapAdmin:DisplayName"] = "Race Administrator",
            });
        builder.Services.AddInfrastructure(
            builder.Configuration,
            runDatabaseMigrations);
        return builder.Build();
    }
}
