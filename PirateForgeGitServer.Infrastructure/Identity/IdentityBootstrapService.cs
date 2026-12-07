using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PirateForgeGitServer.Domain.Identity;

namespace PirateForgeGitServer.Infrastructure.Identity;

internal sealed class IdentityBootstrapService(
    IServiceScopeFactory scopeFactory,
    IOptions<BootstrapAdminOptions> options,
    ILogger<IdentityBootstrapService> logger) : IHostedService
{
    // The Worker and the API both run this bootstrap when they start. On a
    // fresh database they can race each other: one may create a role or the
    // administrator a moment before the other, or the API may start before
    // the Worker has finished creating the tables. Every step below checks
    // for existing data first, so retrying after a short delay is safe and
    // lets the slower process pick up what the faster one already created.
    private const int MaxAttempts = 40;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    private static readonly Action<ILogger, Exception?> LogBootstrapNotConfigured =
        LoggerMessage.Define(
            LogLevel.Information,
            new EventId(1, nameof(LogBootstrapNotConfigured)),
            "Administrator bootstrap is not configured. Existing accounts are unchanged.");

    private static readonly Action<ILogger, int, int, Exception?> LogBootstrapRetry =
        LoggerMessage.Define<int, int>(
            LogLevel.Warning,
            new EventId(2, nameof(LogBootstrapRetry)),
            "Identity bootstrap attempt {Attempt} of {MaxAttempts} hit a startup race (database not ready yet or data created by another process). Retrying.");

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await BootstrapAsync(cancellationToken);
                return;
            }
            catch (Exception exception)
                when (attempt < MaxAttempts && IsStartupRace(exception))
            {
                LogBootstrapRetry(logger, attempt, MaxAttempts, exception);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task BootstrapAsync(CancellationToken cancellationToken)
    {
        // A new scope per attempt gives each retry a clean database context.
        await using var scope = scopeFactory.CreateAsyncScope();
        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        foreach (var roleName in ApplicationRoles.All)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                EnsureSucceeded(
                    await roleManager.CreateAsync(
                        new IdentityRole<Guid>(roleName)),
                    $"create the {roleName} role");
            }
        }

        if (!options.Value.IsConfigured)
        {
            LogBootstrapNotConfigured(logger, null);
            return;
        }

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<PirateForgeUser>>();
        var email = options.Value.Email!.Trim();
        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new PirateForgeUser
            {
                Id = Guid.NewGuid(),
                Email = email,
                UserName = email,
                DisplayName = options.Value.DisplayName!.Trim(),
                EmailConfirmed = true,
                IsActive = true
            };

            EnsureSucceeded(
                await userManager.CreateAsync(user, options.Value.Password!),
                "create the bootstrap administrator");
        }

        if (!await userManager.IsInRoleAsync(user, ApplicationRoles.Administrator))
        {
            EnsureSucceeded(
                await userManager.AddToRoleAsync(
                    user,
                    ApplicationRoles.Administrator),
                "assign the Administrator role");
        }
    }

    private static bool IsStartupRace(Exception exception) =>
        exception is BootstrapConflictException
            or DbUpdateException
            or SqliteException;

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errors = string.Join(
            "; ",
            result.Errors.Select(error => $"{error.Code}: {error.Description}"));

        // "Duplicate..." and "UserAlreadyInRole" mean another process created
        // the same data first. Anything else (for example a password that
        // breaks the password rules) is a real configuration error.
        if (result.Errors.All(error =>
                error.Code.StartsWith("Duplicate", StringComparison.Ordinal)
                || error.Code == "UserAlreadyInRole"))
        {
            throw new BootstrapConflictException(
                $"Another process already completed this step while trying to {operation}: {errors}");
        }

        throw new InvalidOperationException($"Failed to {operation}: {errors}");
    }

    private sealed class BootstrapConflictException(string message)
        : Exception(message);
}
