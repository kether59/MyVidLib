using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public interface IMediaRootRepository
{
    Task<IReadOnlyList<MediaRoot>> GetAllAsync(CancellationToken cancellationToken);
    Task<MediaRoot?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<MediaRoot?> GetByAbsolutePathAsync(string absolutePath, CancellationToken cancellationToken);
    Task AddAsync(MediaRoot mediaRoot, CancellationToken cancellationToken);
    Task UpdateAsync(MediaRoot mediaRoot, CancellationToken cancellationToken);
    Task RemoveAsync(MediaRoot mediaRoot, CancellationToken cancellationToken);
}

