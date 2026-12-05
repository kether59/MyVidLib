using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public sealed class MediaTechnicalAttemptConfiguration : IEntityTypeConfiguration<MediaTechnicalAttempt>
{
    public void Configure(EntityTypeBuilder<MediaTechnicalAttempt> builder)
    {
        builder.ToTable("MediaTechnicalAttempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.ErrorCategory).HasMaxLength(64);
        builder.Property(attempt => attempt.ErrorCode).HasMaxLength(128);
        builder.Property(attempt => attempt.ErrorMessageSafe).HasMaxLength(1000);
        builder.HasIndex(attempt => attempt.MediaFileId)
            .HasDatabaseName("UX_MediaTechnicalAttempts_MediaFileId")
            .IsUnique();
        builder.HasIndex(attempt => new { attempt.Status, attempt.NextAttemptAt })
            .HasDatabaseName("IX_MediaTechnicalAttempts_Status_NextAttempt");
        builder.HasOne(attempt => attempt.MediaFile)
            .WithOne(file => file.TechnicalAttempt)
            .HasForeignKey<MediaTechnicalAttempt>(attempt => attempt.MediaFileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
