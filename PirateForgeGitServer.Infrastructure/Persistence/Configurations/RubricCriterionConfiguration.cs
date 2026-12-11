using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PirateForgeGitServer.Domain.Courses;

namespace PirateForgeGitServer.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures persistence for <see cref="RubricCriterion"/>.
/// </summary>
public sealed class RubricCriterionConfiguration : IEntityTypeConfiguration<RubricCriterion>
{
    private const int PointsPrecision = 10;
    private const int PointsScale = 2;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<RubricCriterion> builder)
    {
        builder.ToTable(
            "RubricCriteria",
            table => table.HasCheckConstraint(
                "CK_RubricCriteria_Points_NonNegative",
                "[Points] >= 0"));
        builder.HasKey(value => value.RubricCriterionId);
        builder.Property(value => value.Name)
            .HasMaxLength(RubricCriterion.MaxNameLength)
            .IsRequired();
        builder.Property(value => value.Points)
            .HasPrecision(PointsPrecision, PointsScale);
    }
}
