using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public sealed class MediaStreamConfiguration : IEntityTypeConfiguration<MediaStream>
{
    public void Configure(EntityTypeBuilder<MediaStream> builder)
    {
        builder.ToTable("MediaStreams");
        builder.HasKey(stream => stream.Id);
        builder.HasDiscriminator<MediaStreamType>("StreamType")
            .HasValue<MediaVideoStream>(MediaStreamType.Video)
            .HasValue<MediaAudioStream>(MediaStreamType.Audio)
            .HasValue<MediaSubtitleStream>(MediaStreamType.Subtitle);
        builder.Property(stream => stream.StreamType).IsRequired();
        builder.HasIndex(stream => new { stream.MediaTechnicalAnalysisId, stream.StreamIndex })
            .HasDatabaseName("UX_MediaStreams_Analysis_StreamIndex")
            .IsUnique();
        builder.HasOne(stream => stream.MediaTechnicalAnalysis)
            .WithMany(analysis => analysis.Streams)
            .HasForeignKey(stream => stream.MediaTechnicalAnalysisId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
