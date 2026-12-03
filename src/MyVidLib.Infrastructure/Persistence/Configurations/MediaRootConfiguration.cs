using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration de l'entité MediaRoot : état d'availability, chemin absolu, mode casse.
/// </summary>
public class MediaRootConfiguration : IEntityTypeConfiguration<MediaRoot>
{
    public void Configure(EntityTypeBuilder<MediaRoot> builder)
    {
        builder.ToTable("MediaRoots");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.NormalizedAbsolutePath)
            .IsRequired()
            .HasMaxLength(32767);

        builder.Ignore(e => e.AvailabilityDiagnostic);

        builder.HasIndex(e => e.AvailabilityStatus)
            .HasDatabaseName("IX_MediaRoots_AvailabilityStatus");

        builder.HasIndex(e => e.AbsolutePath)
            .HasDatabaseName("UQ_MediaRoots_AbsolutePath")
            .IsUnique();

        builder.HasIndex(e => e.NormalizedAbsolutePath)
            .HasDatabaseName("UQ_MediaRoots_NormalizedAbsolutePath")
            .IsUnique();
    }
}