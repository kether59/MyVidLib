using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration de l'entité MediaWork en héritage TPH.
/// (Le discriminateur WorkType est configuré directement dans OnModelCreating après ApplyConfigurationsFromAssembly
/// afin d'être appliqué en dernier et ne pas être réinitialisé par d'autres configurations.)
/// </summary>
public class MediaWorkConfiguration : IEntityTypeConfiguration<MediaWork>
{
    public void Configure(EntityTypeBuilder<MediaWork> builder)
    {
        // Table name and schema
        builder.ToTable("MediaWorks", table =>
        {
            table.HasTrigger("TR_MediaWorks_Episode_SeasonRequired_Insert");
            table.HasTrigger("TR_MediaWorks_Episode_SeasonRequired_Update");
            table.HasTrigger("TR_MediaWorks_Episode_SeasonSeries_Insert");
            table.HasTrigger("TR_MediaWorks_Episode_SeasonSeries_Update");
            table.HasTrigger("TR_MediaWorks_NoSeriesAssignment_Update");
        });

        // Primary key
        builder.HasKey(e => e.Id);

        builder.HasOne(e => e.Series)
            .WithMany()
            .HasForeignKey(e => e.SeriesWorkId)
            .OnDelete(DeleteBehavior.Restrict);

        // Index on WorkType for common queries
        builder.HasIndex(e => e.WorkType)
            .HasDatabaseName("IX_MediaWorks_WorkType");
    }
}