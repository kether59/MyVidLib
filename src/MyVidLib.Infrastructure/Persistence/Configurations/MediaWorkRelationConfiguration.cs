using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration des relations œuvre-œuvre (MediaWorkRelation) :
/// deux FK distinctes vers la table TPH MediaWorks (source et cible), sans cascade delete.
/// Les navigations SourceWork/TargetWork ne sont pas mappées (relations TPH auto-référentes).
/// </summary>
public class MediaWorkRelationConfiguration : IEntityTypeConfiguration<MediaWorkRelation>
{
    public void Configure(EntityTypeBuilder<MediaWorkRelation> builder)
    {
        builder.ToTable("MediaWorkRelations");

        builder.HasKey(e => e.Id);

        // FK vers la table MediaWorks (source) sans navigation inverse.
        builder.HasOne<MediaWork>()
            .WithMany()
            .HasForeignKey(e => e.SourceWorkId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK vers la table MediaWorks (cible) sans navigation inverse.
        builder.HasOne<MediaWork>()
            .WithMany()
            .HasForeignKey(e => e.TargetWorkId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.SourceWorkId)
            .HasDatabaseName("IX_MediaWorkRelations_SourceWorkId");

        builder.HasIndex(e => e.TargetWorkId)
            .HasDatabaseName("IX_MediaWorkRelations_TargetWorkId");
    }
}
