using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence.Configurations;

public sealed class MediaScanScopeConfiguration : IEntityTypeConfiguration<MediaScanScope>
{
    public void Configure(EntityTypeBuilder<MediaScanScope> builder)
    {
        builder.ToTable("MediaScanScopes");
        builder.HasKey(scope => scope.Id);
        builder.HasIndex(scope => new { scope.MediaScanId, scope.RelativeDirectoryPath })
            .HasDatabaseName("UQ_MediaScanScopes_Scan_RelativePath")
            .IsUnique();
    }
}
