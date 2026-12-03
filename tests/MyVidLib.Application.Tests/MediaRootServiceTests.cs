using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Tests;

public class MediaRootServiceTests
{
    [Fact]
    public async Task AddAsync_ValidatesNameAndPersistsRoot()
    {
        var repository = new InMemoryMediaRootRepository();
        var pathService = new StubMediaRootPathService
        {
            NormalizedPath = @"C:\Media"
        };
        var service = new MediaRootService(repository, pathService);

        var result = await service.AddAsync(
            "Movies",
            @"C:\Media",
            PathCaseMode.Insensitive,
            CancellationToken.None);

        Assert.Equal("Movies", result.Name);
        Assert.Equal(@"C:\Media", result.AbsolutePath);
        Assert.Single(repository.MediaRoots);
    }

    [Fact]
    public async Task AddAsync_RejectsBlankName()
    {
        var service = new MediaRootService(
            new InMemoryMediaRootRepository(),
            new StubMediaRootPathService());

        await Assert.ThrowsAsync<MediaRootValidationException>(
            () => service.AddAsync(
                " ",
                @"C:\Media",
                PathCaseMode.Insensitive,
                CancellationToken.None));
    }

    [Fact]
    public async Task AddAsync_RejectsDuplicateCaseInsensitivePath()
    {
        var repository = new InMemoryMediaRootRepository();
        repository.MediaRoots.Add(new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Existing",
            AbsolutePath = @"C:\MEDIA",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = DateTime.UtcNow
        });
        var service = new MediaRootService(
            repository,
            new StubMediaRootPathService { NormalizedPath = @"C:\media" });

        await Assert.ThrowsAsync<MediaRootDuplicateException>(
            () => service.AddAsync(
                "Movies",
                @"C:\media",
                PathCaseMode.Insensitive,
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateAsync_PreservesIdAndRefreshesAvailability()
    {
        var repository = new InMemoryMediaRootRepository();
        var original = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Old name",
            AbsolutePath = @"C:\Old",
            AvailabilityStatus = MediaRootAvailabilityStatus.Inaccessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = DateTime.UtcNow
        };
        repository.MediaRoots.Add(original);
        var pathService = new StubMediaRootPathService
        {
            NormalizedPath = @"D:\Media",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible
        };
        var service = new MediaRootService(repository, pathService);

        var result = await service.UpdateAsync(
            original.Id,
            "New name",
            @"D:\Media",
            PathCaseMode.Sensitive,
            CancellationToken.None);

        Assert.Equal(original.Id, result.Id);
        Assert.Equal("New name", result.Name);
        Assert.Equal(@"D:\Media", result.AbsolutePath);
        Assert.Equal(MediaRootAvailabilityStatus.Accessible, result.AvailabilityStatus);
    }

    [Fact]
    public async Task DisableThenEnable_UpdatesAvailabilityWithoutDeletingRoot()
    {
        var repository = new InMemoryMediaRootRepository();
        var root = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Movies",
            AbsolutePath = @"C:\Media",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = DateTime.UtcNow
        };
        repository.MediaRoots.Add(root);
        var service = new MediaRootService(
            repository,
            new StubMediaRootPathService
            {
                AvailabilityStatus = MediaRootAvailabilityStatus.Accessible
            });

        var disabled = await service.SetEnabledAsync(
            root.Id,
            false,
            CancellationToken.None);
        Assert.Equal(MediaRootAvailabilityStatus.Disabled, disabled.AvailabilityStatus);

        var enabled = await service.SetEnabledAsync(
            root.Id,
            true,
            CancellationToken.None);
        Assert.Equal(MediaRootAvailabilityStatus.Accessible, enabled.AvailabilityStatus);
        Assert.Single(repository.MediaRoots);
    }

    [Fact]
    public async Task RemoveAsync_RemovesOnlyRootEntity()
    {
        var repository = new InMemoryMediaRootRepository();
        var root = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Movies",
            AbsolutePath = @"C:\Media",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = DateTime.UtcNow
        };
        repository.MediaRoots.Add(root);
        var service = new MediaRootService(
            repository,
            new StubMediaRootPathService());

        await service.RemoveAsync(root.Id, CancellationToken.None);

        Assert.Empty(repository.MediaRoots);
    }

    [Theory]
    [InlineData(PathCaseMode.Insensitive, PathCaseMode.Insensitive, true)]
    [InlineData(PathCaseMode.Sensitive, PathCaseMode.Sensitive, false)]
    [InlineData(PathCaseMode.Insensitive, PathCaseMode.Sensitive, true)]
    [InlineData(PathCaseMode.Sensitive, PathCaseMode.Insensitive, true)]
    public async Task AddAsync_AppliesEffectiveCaseModeForExistingSources(
        PathCaseMode existingMode,
        PathCaseMode newMode,
        bool shouldReject)
    {
        var repository = new InMemoryMediaRootRepository();
        repository.MediaRoots.Add(new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Existing",
            AbsolutePath = @"C:\MEDIA",
            NormalizedAbsolutePath = existingMode == PathCaseMode.Insensitive
                ? @"C:\MEDIA"
                : @"C:\MEDIA",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = existingMode,
            CreatedAt = DateTime.UtcNow
        });
        var service = new MediaRootService(
            repository,
            new StubMediaRootPathService { NormalizedPath = @"C:\media" });

        if (shouldReject)
        {
            await Assert.ThrowsAsync<MediaRootDuplicateException>(
                () => service.AddAsync(
                    "New",
                    @"C:\media",
                    newMode,
                    CancellationToken.None));
        }
        else
        {
            var result = await service.AddAsync(
                "New",
                @"C:\media",
                newMode,
                CancellationToken.None);
            Assert.Equal(@"C:\media", result.AbsolutePath);
        }
    }

    [Fact]
    public async Task AddAsync_RejectsStrictlyIdenticalSensitivePath()
    {
        var repository = new InMemoryMediaRootRepository();
        repository.MediaRoots.Add(new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Existing",
            AbsolutePath = @"C:\Media",
            NormalizedAbsolutePath = @"C:\Media",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Sensitive,
            CreatedAt = DateTime.UtcNow
        });
        var service = new MediaRootService(
            repository,
            new StubMediaRootPathService { NormalizedPath = @"C:\Media" });

        await Assert.ThrowsAsync<MediaRootDuplicateException>(
            () => service.AddAsync(
                "New",
                @"C:\Media",
                PathCaseMode.Sensitive,
                CancellationToken.None));
    }

    [Fact]
    public async Task AddAsync_ConcurrentMixedCaseCreatesOnlyOneSource()
    {
        var repository = new InMemoryMediaRootRepository();
        var service = new MediaRootService(
            repository,
            new StubMediaRootPathService());

        var tasks = new[]
        {
            service.AddAsync(
                "First",
                @"C:\Media",
                PathCaseMode.Sensitive,
                CancellationToken.None),
            service.AddAsync(
                "Second",
                @"C:\media",
                PathCaseMode.Insensitive,
                CancellationToken.None)
        };

        var outcomes = await Task.WhenAll(tasks.Select(RecordOutcomeAsync));
        Assert.Equal(1, outcomes.Count(outcome => outcome == "Created"));
        Assert.Equal(1, outcomes.Count(outcome => outcome == "Duplicate"));
    }

    private static async Task<string> RecordOutcomeAsync(
        Task<MediaRootDto> operation)
    {
        try
        {
            await operation.ConfigureAwait(false);
            return "Created";
        }
        catch (MediaRootDuplicateException)
        {
            return "Duplicate";
        }
    }

    private sealed class InMemoryMediaRootRepository : IMediaRootRepository
    {
        public List<MediaRoot> MediaRoots { get; } = [];

        public Task<IReadOnlyList<MediaRoot>> GetAllAsync(
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MediaRoot>>(MediaRoots.ToArray());
        }

        public Task<MediaRoot?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(MediaRoots.FirstOrDefault(root => root.Id == id));
        }

        public Task<MediaRoot?> GetByAbsolutePathAsync(
            string absolutePath,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(
                MediaRoots.FirstOrDefault(root => root.AbsolutePath == absolutePath));
        }

        public Task AddAsync(
            MediaRoot mediaRoot,
            CancellationToken cancellationToken)
        {
            MediaRoots.Add(mediaRoot);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(
            MediaRoot mediaRoot,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task RemoveAsync(
            MediaRoot mediaRoot,
            CancellationToken cancellationToken)
        {
            MediaRoots.Remove(mediaRoot);
            return Task.CompletedTask;
        }
    }

    private sealed class StubMediaRootPathService : IMediaRootPathService
    {
        public string NormalizedPath { get; set; } = @"C:\Media";
        public MediaRootAvailabilityStatus AvailabilityStatus { get; set; }

        public Task<string> NormalizeAndValidateAsync(
            string absolutePath,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(NormalizedPath);
        }

        public Task<MediaRootAvailabilityProbe> CheckAvailabilityAsync(
            string absolutePath,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new MediaRootAvailabilityProbe(
                AvailabilityStatus,
                MediaRootAvailabilityDiagnostic.NotChecked));
        }
    }
}
