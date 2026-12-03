using Microsoft.EntityFrameworkCore;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence;

public sealed class EfMediaRootRepository : IMediaRootRepository
{
    private readonly MyVidLibDbContext _context;

    public EfMediaRootRepository(MyVidLibDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<MediaRoot>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        return await _context.MediaRoots
            .AsNoTracking()
            .OrderBy(root => root.Name)
            .ThenBy(root => root.AbsolutePath)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<MediaRoot?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return _context.MediaRoots
            .SingleOrDefaultAsync(root => root.Id == id, cancellationToken);
    }

    public Task<MediaRoot?> GetByAbsolutePathAsync(
        string absolutePath,
        CancellationToken cancellationToken)
    {
        return _context.MediaRoots
            .SingleOrDefaultAsync(
                root => root.AbsolutePath == absolutePath,
                cancellationToken);
    }

    public async Task AddAsync(
        MediaRoot mediaRoot,
        CancellationToken cancellationToken)
    {
        _context.MediaRoots.Add(mediaRoot);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(
        MediaRoot mediaRoot,
        CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveAsync(
        MediaRoot mediaRoot,
        CancellationToken cancellationToken)
    {
        _context.MediaRoots.Remove(mediaRoot);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

