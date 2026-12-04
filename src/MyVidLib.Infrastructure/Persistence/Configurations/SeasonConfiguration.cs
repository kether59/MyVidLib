using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public class SeasonConfiguration : IEntityTypeConfiguration<Season>
{
    public void Configure(EntityTypeBuilder<Season> builder)
    {
        builder.ToTable("Seasons", table =>
            table.HasTrigger("TR_Seasons_SeriesOwner_Update"));

        builder.HasKey(e => e.Id);

        builder.HasOne(e => e.Series)
            .WithMany()
            .HasForeignKey(e => e.SeriesWorkId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.SeriesWorkId, e.SeasonNumber })
            .HasDatabaseName("UX_Seasons_Series_Number")
            .IsUnique()
            .HasFilter("\"SeasonNumber\" IS NOT NULL");

        builder.HasIndex(e => new { e.SeriesWorkId, e.SeasonKind })
            .HasDatabaseName("UX_Seasons_Series_TechnicalKind")
            .IsUnique()
            .HasFilter("\"SeasonKind\" IN (1, 2)");

    }
}
