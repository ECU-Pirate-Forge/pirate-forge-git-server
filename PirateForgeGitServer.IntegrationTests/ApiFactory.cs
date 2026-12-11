using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PirateForgeGitServer.ApiService;
using PirateForgeGitServer.Infrastructure.Persistence;
using PirateForgeGitServer.Infrastructure.Storage;

namespace PirateForgeGitServer.IntegrationTests;

public sealed class ApiFactory : WebApplicationFactory<AssemblyMarker>
{
    public const string AdministratorEmail = "admin@example.edu";
    public const string AdministratorPassword = "Correct-Horse-42!";

    private readonly string _storageRoot =
        Path.Combine(Path.GetTempPath(), $"pirate-forge-api-tests-{Guid.NewGuid():N}");

    public string StorageRoot => _storageRoot;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("PirateForge:Storage:RootPath", _storageRoot);
        builder.UseSetting(
            "PirateForge:BootstrapAdmin:Email",
            AdministratorEmail);
        builder.UseSetting(
            "PirateForge:BootstrapAdmin:Password",
            AdministratorPassword);
        builder.UseSetting(
            "PirateForge:BootstrapAdmin:DisplayName",
            "Test Administrator");
        builder.UseEnvironment("Development");

        // The API no longer runs database migrations (the Worker does that in
        // the real app), so create the test database before any other
        // startup work. Inserting at index 0 makes this hosted service start
        // first, ahead of the identity bootstrap that needs the tables.
        builder.ConfigureTestServices(services =>
            services.Insert(
                0,
                ServiceDescriptor.Singleton<IHostedService, TestDatabaseInitializer>()));
    }

    private sealed class TestDatabaseInitializer(
        StoragePaths storagePaths,
        IServiceScopeFactory scopeFactory) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(storagePaths.DatabaseDirectory);
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider
                .GetRequiredService<PirateForgeDbContext>();
            await context.Database.MigrateAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing && Directory.Exists(_storageRoot))
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in Directory.EnumerateFiles(
                         _storageRoot,
                         "*",
                         SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_storageRoot, recursive: true);
        }
    }
}
