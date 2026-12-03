using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration de MediaFileAssignment : unicité de l'association Primary par œuvre,
/// unicité de fichier principal actif par fichier.
/// </summary>
public class MediaFileAssignmentConfiguration : IEntityTypeConfiguration<MediaFileAssignment>
{
    public void Configure(EntityTypeBuilder<MediaFileAssignment> builder)
    {
        builder.ToTable("MediaFileAssignments", table =>
        {
            table.HasTrigger("TR_MediaFileAssignments_NoSeries_Insert");
            table.HasTrigger("TR_MediaFileAssignments_NoSeries_Update");
        });

        builder.HasKey(e => e.Id);

        // Explicit relationships: no cascade delete to protect catalogue data.
        builder.HasOne(e => e.MediaWork)
            .WithMany(m => m.MediaFileAssignments)
            .HasForeignKey(e => e.MediaWorkId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.MediaFile)
            .WithMany()
            .HasForeignKey(e => e.MediaFileId)
            .OnDelete(DeleteBehavior.Restrict);

        // Unique partial index: one active Primary association per work
        // Role = Primary (0), IsArchived = 0
        builder.HasIndex(e => new { e.MediaWorkId, e.Role, e.IsArchived })
            .HasDatabaseName("UX_MediaFileAssignments_Work_PrimaryActive")
            .IsUnique()
            .HasFilter("\"Role\" = 0 AND \"IsArchived\" = 0");

        // Unique partial index: a physical file cannot be primary active for multiple works
        // Role = Primary (0), IsArchived = 0
        builder.HasIndex(e => new { e.MediaFileId, e.Role, e.IsArchived })
            .HasDatabaseName("UX_MediaFileAssignments_File_PrimaryActive")
            .IsUnique()
            .HasFilter("\"Role\" = 0 AND \"IsArchived\" = 0");

        // Non-unique index for work-file association lookup
        builder.HasIndex(e => new { e.MediaWorkId, e.MediaFileId })
            .HasDatabaseName("IX_MediaFileAssignments_Work_File");
    }
}