using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public sealed class MediaIdentificationProposalConfiguration
    : IEntityTypeConfiguration<MediaIdentificationProposal>
{
    public void Configure(EntityTypeBuilder<MediaIdentificationProposal> builder)
    {
        builder.ToTable("MediaIdentificationProposals");
        builder.HasKey(proposal => proposal.Id);

        builder.Property(proposal => proposal.ParserVersion)
            .IsRequired()
            .HasMaxLength(32);
        builder.Property(proposal => proposal.EvidenceJson).IsRequired();
        builder.Property(proposal => proposal.AmbiguousFieldsJson).IsRequired();

        builder.HasIndex(proposal => proposal.MediaFileId)
            .HasDatabaseName("UX_MediaIdentificationProposals_MediaFile")
            .IsUnique();

        builder.HasIndex(proposal => new { proposal.Status, proposal.LastAnalyzedAt })
            .HasDatabaseName("IX_MediaIdentificationProposals_Status_AnalyzedAt");

        builder.HasOne(proposal => proposal.MediaFile)
            .WithOne(file => file.IdentificationProposal)
            .HasForeignKey<MediaIdentificationProposal>(proposal => proposal.MediaFileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(proposal => proposal.ResolvedMediaWork)
            .WithMany(work => work.IdentificationProposals)
            .HasForeignKey(proposal => proposal.ResolvedMediaWorkId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
