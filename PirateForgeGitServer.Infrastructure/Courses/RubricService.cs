using Microsoft.EntityFrameworkCore;
using PirateForgeGitServer.Domain.Courses;
using PirateForgeGitServer.Infrastructure.Persistence;

namespace PirateForgeGitServer.Infrastructure.Courses;

/// <summary>
/// Provides read access to reusable grading rubrics.
/// </summary>
public sealed class RubricService(
    IDbContextFactory<PirateForgeDbContext> dbContextFactory)
{
    /// <summary>
    /// Lists rubrics with their criteria, ordered by rubric name.
    /// </summary>
    /// <param name="cancellationToken">The token to cancel the query.</param>
    /// <returns>The available reusable rubrics.</returns>
    public async Task<IReadOnlyList<Rubric>> ListAsync(
        CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(
            cancellationToken);
        return await context.Rubrics
            .AsNoTracking()
            .Include(value => value.Criteria)
            .OrderBy(value => value.Name)
            .ToArrayAsync(cancellationToken);
    }
}
