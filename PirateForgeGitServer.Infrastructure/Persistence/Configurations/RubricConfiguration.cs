using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PirateForgeGitServer.Domain.Courses;

namespace PirateForgeGitServer.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures persistence for <see cref="Rubric"/>.
/// </summary>
public sealed class RubricConfiguration : IEntityTypeConfiguration<Rubric>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Rubric> builder)
    {
        builder.ToTable("Rubrics");
        builder.HasKey(value => value.RubricId);
        builder.Property(value => value.Name)
            .HasMaxLength(Rubric.MaxNameLength)
            .IsRequired();
        builder.Property(value => value.Description)
            .HasMaxLength(Rubric.MaxDescriptionLength);
        builder.HasMany(value => value.Criteria)
            .WithOne(value => value.Rubric)
            .HasForeignKey(value => value.RubricId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(value => value.Criteria)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
