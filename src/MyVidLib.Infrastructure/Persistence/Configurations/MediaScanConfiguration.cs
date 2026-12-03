using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public sealed class MediaScanConfiguration : IEntityTypeConfiguration<MediaScan>
{
    public void Configure(EntityTypeBuilder<MediaScan> builder)
    {
        builder.ToTable("MediaScans");
        builder.HasKey(scan => scan.Id);
        builder.Property(scan => scan.MediaRootNameSnapshot)
            .HasMaxLength(200);
        builder.Property(scan => scan.MediaRootPathSnapshot)
            .HasMaxLength(32767);
        builder.HasIndex(scan => new { scan.MediaRootId, scan.StartedAt })
            .HasDatabaseName("IX_MediaScans_MediaRootId_StartedAt");
        builder.HasOne(scan => scan.MediaRoot)
            .WithMany(root => root.Scans)
            .HasForeignKey(scan => scan.MediaRootId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
