using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public sealed class MediaTechnicalAnalysisConfiguration : IEntityTypeConfiguration<MediaTechnicalAnalysis>
{
    public void Configure(EntityTypeBuilder<MediaTechnicalAnalysis> builder)
    {
        builder.ToTable("MediaTechnicalAnalyses");
        builder.HasKey(analysis => analysis.Id);
        builder.Property(analysis => analysis.FFprobeVersion).IsRequired().HasMaxLength(64);
        builder.Property(analysis => analysis.ContainerFormatName).HasMaxLength(512);
        builder.HasIndex(analysis => analysis.MediaFileId)
            .HasDatabaseName("UX_MediaTechnicalAnalyses_MediaFileId")
            .IsUnique();
        builder.HasOne(analysis => analysis.MediaFile)
            .WithOne(file => file.TechnicalAnalysis)
            .HasForeignKey<MediaTechnicalAnalysis>(analysis => analysis.MediaFileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
