using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public interface IMediaRootPathService
{
    Task<string> NormalizeAndValidateAsync(
        string absolutePath,
        CancellationToken cancellationToken);

    Task<MediaRootAvailabilityProbe> CheckAvailabilityAsync(
        string absolutePath,
        CancellationToken cancellationToken);
}

