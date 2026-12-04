using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration de la spécialisation Episode (TPH) :
/// relation obligatoire vers Season et garde-fou SeasonId.
/// </summary>
public class EpisodeConfiguration : IEntityTypeConfiguration<Episode>
{
    public void Configure(EntityTypeBuilder<Episode> builder)
    {
        // SeasonId obligatoire pour un Episode (non-nullable côté CLR).
        builder.Property(e => e.SeasonId).IsRequired();

        // Relation obligatoire Episode.SeasonId -> Season.Id (pas de suppression en cascade).
        builder.HasOne(e => e.Season)
            .WithMany(s => s.Episodes)
            .HasForeignKey(e => e.SeasonId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.SeasonId, e.InternalEpisodeNumber })
            .HasDatabaseName("UX_MediaWorks_Season_EpisodeNumber")
            .IsUnique()
            .HasFilter("\"WorkType\" = 2 AND \"InternalEpisodeNumber\" IS NOT NULL");
    }
}
