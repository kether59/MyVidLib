using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;
using MyVidLib.Infrastructure.Scanning;

namespace MyVidLib.Infrastructure.Tests;

public class MediaScannerTests
{
    [Fact]
    public async Task ScanAsync_RecursesIndexesSupportedExtensionsAndPersistsHistory()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var nestedPath = Path.Combine(rootPath, "Season 1");
        Directory.CreateDirectory(nestedPath);
        await File.WriteAllTextAsync(Path.Combine(rootPath, "movie.MKV"), "video");
        await File.WriteAllTextAsync(Path.Combine(nestedPath, "episode.mp4"), "video");
        await File.WriteAllTextAsync(Path.Combine(nestedPath, "notes.txt"), "not video");
        var root = await AddRootAsync(context, rootPath);
        var scanner = CreateScanner(context, new TestTimeProvider(DateTimeOffset.UtcNow));

        try
        {
            var result = await scanner.ScanAsync(
                root.Id,
                "test-correlation",
                progress: null,
                CancellationToken.None);

            Assert.Equal(ScanStatus.Completed, result.Status);
            Assert.Equal(2, result.FilesDiscoveredCount);
            Assert.Equal(2, result.FilesAddedCount);
            Assert.Equal(0, result.ErrorCount);

            var indexedFiles = await context.MediaFiles
                .Where(file => file.MediaRootId == root.Id)
                .OrderBy(file => file.RelativePath)
                .ToArrayAsync();
            Assert.Equal(2, indexedFiles.Length);
            Assert.Contains(indexedFiles, file =>
                file.RelativePath == @"Season 1\episode.mp4"
                && file.NormalizedRelativePath == @"SEASON 1\EPISODE.MP4"
                && file.AvailabilityStatus == MediaFileAvailabilityStatus.Present);
            Assert.Contains(indexedFiles, file =>
                file.RelativePath == "movie.MKV"
                && file.Extension == ".mkv"
                && file.SourceLastModifiedAt.HasValue);

            var scopes = await context.MediaScanScopes
                .Where(scope => scope.MediaScanId == result.Id)
                .ToArrayAsync();
            Assert.Equal(2, scopes.Length);
            Assert.All(scopes, scope =>
                Assert.Equal(EnumerationStatus.Completed, scope.EnumerationStatus));

            var history = await scanner.GetRecentScansAsync(root.Id, 10, CancellationToken.None);
            Assert.Equal(result.Id, Assert.Single(history).Id);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ScanHistory_SurvivesRemovalOfItsMediaRoot()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var root = await AddRootAsync(context, rootPath);
        var scanner = CreateScanner(context, TimeProvider.System);

        try
        {
            var scan = await scanner.ScanAsync(root.Id, null, null, CancellationToken.None);
            context.ChangeTracker.Clear();
            var rootToRemove = await context.MediaRoots.SingleAsync(item => item.Id == root.Id);
            context.MediaRoots.Remove(rootToRemove);
            await context.SaveChangesAsync();

            var storedScan = await context.MediaScans.SingleAsync();
            Assert.Equal(scan.Id, storedScan.Id);
            Assert.Null(storedScan.MediaRootId);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ScanAsync_DoesNotTreatVideoNamedDirectoriesAsMediaFiles()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var directoryPath = Path.Combine(rootPath, "collection.mp4");
        Directory.CreateDirectory(directoryPath);
        await File.WriteAllTextAsync(Path.Combine(directoryPath, "notes.txt"), "not video");
        var root = await AddRootAsync(context, rootPath);
        var scanner = CreateScanner(context, TimeProvider.System);

        try
        {
            var result = await scanner.ScanAsync(root.Id, null, null, CancellationToken.None);

            Assert.Equal(0, result.FilesDiscoveredCount);
            Assert.Empty(await context.MediaFiles.ToArrayAsync());
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ScanAsync_TracksChangesAndRequiresThreeAbsencesOverTwentyFourHours()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var filePath = Path.Combine(rootPath, "movie.mp4");
        await File.WriteAllTextAsync(filePath, "one");
        var root = await AddRootAsync(context, rootPath);
        var timeProvider = new TestTimeProvider(
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var scanner = CreateScanner(context, timeProvider);

        try
        {
            var firstScan = await scanner.ScanAsync(
                root.Id,
                null,
                progress: null,
                CancellationToken.None);
            Assert.Equal(1, firstScan.FilesAddedCount);

            await File.WriteAllTextAsync(filePath, "changed-content");
            File.SetLastWriteTimeUtc(filePath, timeProvider.GetUtcNow().UtcDateTime.AddMinutes(1));
            var changedScan = await scanner.ScanAsync(
                root.Id,
                null,
                progress: null,
                CancellationToken.None);
            Assert.Equal(1, changedScan.FilesChangedCount);

            File.Delete(filePath);
            var firstAbsence = await scanner.ScanAsync(
                root.Id,
                null,
                progress: null,
                CancellationToken.None);
            Assert.Equal(0, firstAbsence.FilesMarkedMissingCount);
            Assert.Equal(
                MediaFileAvailabilityStatus.Present,
                (await context.MediaFiles.SingleAsync()).AvailabilityStatus);

            timeProvider.Advance(TimeSpan.FromHours(23));
            var secondAbsence = await scanner.ScanAsync(
                root.Id,
                null,
                progress: null,
                CancellationToken.None);
            Assert.Equal(0, secondAbsence.FilesMarkedMissingCount);

            timeProvider.Advance(TimeSpan.FromHours(1));
            var thirdAbsence = await scanner.ScanAsync(
                root.Id,
                null,
                progress: null,
                CancellationToken.None);
            var missingFile = await context.MediaFiles.SingleAsync();
            Assert.Equal(1, thirdAbsence.FilesMarkedMissingCount);
            Assert.Equal(MediaFileAvailabilityStatus.Missing, missingFile.AvailabilityStatus);
            Assert.Equal(3, missingFile.ConsecutiveMissingScans);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ScanAsync_RebuildsFileKeysWhenSourceCaseModeChanges()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        await File.WriteAllTextAsync(Path.Combine(rootPath, "Movie.mp4"), "video");
        var root = await AddRootAsync(context, rootPath);
        var scanner = CreateScanner(context, TimeProvider.System);

        try
        {
            await scanner.ScanAsync(root.Id, null, null, CancellationToken.None);
            root.PathCaseMode = PathCaseMode.Sensitive;
            await context.SaveChangesAsync();

            var result = await scanner.ScanAsync(root.Id, null, null, CancellationToken.None);
            var files = await context.MediaFiles
                .Where(file => file.MediaRootId == root.Id)
                .ToArrayAsync();

            Assert.Equal(0, result.FilesAddedCount);
            Assert.Equal("Movie.mp4", Assert.Single(files).NormalizedRelativePath);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ScanAsync_UnavailableRootDoesNotChangeIndexedFileAvailability()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var root = await AddRootAsync(context, rootPath);
        var verifiedAt = DateTime.UtcNow.AddDays(-1);
        var file = new MediaFile
        {
            Id = Guid.NewGuid(),
            MediaRootId = root.Id,
            RelativePath = "movie.mkv",
            NormalizedRelativePath = "MOVIE.MKV",
            Name = "movie.mkv",
            Extension = ".mkv",
            SizeBytes = 10,
            AvailabilityStatus = MediaFileAvailabilityStatus.Present,
            LastSeenAt = verifiedAt,
            LastVerifiedAt = verifiedAt
        };
        context.MediaFiles.Add(file);
        await context.SaveChangesAsync();
        Directory.Delete(rootPath, recursive: true);
        var scanner = CreateScanner(context, TimeProvider.System);

        var result = await scanner.ScanAsync(
            root.Id,
            null,
            progress: null,
            CancellationToken.None);

        var storedFile = await context.MediaFiles.SingleAsync();
        Assert.Equal(ScanStatus.Failed, result.Status);
        Assert.Equal(1, result.ErrorCount);
        Assert.Equal(MediaFileAvailabilityStatus.Present, storedFile.AvailabilityStatus);
        Assert.Equal(verifiedAt, storedFile.LastSeenAt);
        Assert.Equal(verifiedAt, storedFile.LastVerifiedAt);
    }

    [Fact]
    public async Task ScanAsync_IncompleteSubdirectoryDoesNotMarkItsFilesMissing()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var nestedPath = Path.Combine(rootPath, "Season 1");
        Directory.CreateDirectory(nestedPath);
        await File.WriteAllTextAsync(Path.Combine(nestedPath, "episode.mp4"), "video");
        var root = await AddRootAsync(context, rootPath);
        var verifiedAt = DateTime.UtcNow.AddHours(-2);
        context.MediaFiles.Add(new MediaFile
        {
            Id = Guid.NewGuid(),
            MediaRootId = root.Id,
            RelativePath = @"Season 1\episode.mp4",
            NormalizedRelativePath = @"SEASON 1\EPISODE.MP4",
            Name = "episode.mp4",
            Extension = ".mp4",
            SizeBytes = 5,
            AvailabilityStatus = MediaFileAvailabilityStatus.Present,
            LastSeenAt = verifiedAt,
            LastVerifiedAt = verifiedAt
        });
        await context.SaveChangesAsync();
        var scanner = CreateScanner(context, TimeProvider.System);

        try
        {
            var result = await scanner.ScanAsync(
                root.Id,
                null,
                new InlineProgress<MediaScanProgressDto>(_ =>
                    Directory.Delete(nestedPath, recursive: true)),
                CancellationToken.None);

            var storedFile = await context.MediaFiles.SingleAsync();
            Assert.Equal(ScanStatus.Partial, result.Status);
            Assert.Equal(0, result.FilesMarkedMissingCount);
            Assert.Equal(MediaFileAvailabilityStatus.Present, storedFile.AvailabilityStatus);
            Assert.Equal(verifiedAt, storedFile.LastVerifiedAt);
            Assert.Contains(
                await context.MediaScanScopes
                    .Where(scope => scope.MediaScanId == result.Id)
                    .Select(scope => scope.EnumerationStatus)
                    .ToArrayAsync(),
                status => status == EnumerationStatus.Failed);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public async Task ScanAsync_CancellationPersistsPartialObservationsAndHistory()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var rootPath = CreateTemporaryDirectory();
        var nestedPath = Path.Combine(rootPath, "Season 1");
        Directory.CreateDirectory(nestedPath);
        await File.WriteAllTextAsync(Path.Combine(rootPath, "movie.mkv"), "video");
        await File.WriteAllTextAsync(Path.Combine(nestedPath, "episode.mp4"), "video");
        var root = await AddRootAsync(context, rootPath);
        var scanner = CreateScanner(context, TimeProvider.System);
        using var cancellation = new CancellationTokenSource();

        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                scanner.ScanAsync(
                    root.Id,
                    null,
                    new InlineProgress<MediaScanProgressDto>(_ => cancellation.Cancel()),
                    cancellation.Token));

            var scan = await context.MediaScans.SingleAsync();
            Assert.Equal(ScanStatus.Cancelled, scan.Status);
            Assert.Equal(1, await context.MediaFiles.CountAsync());
            Assert.Contains(
                await context.MediaScanScopes
                    .Where(scope => scope.MediaScanId == scan.Id)
                    .Select(scope => scope.EnumerationStatus)
                    .ToArrayAsync(),
                status => status == EnumerationStatus.NotReached);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    private static async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static MyVidLibDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<MyVidLibDbContext>()
            .UseSqlite(connection)
            .Options;
        return new MyVidLibDbContext(options);
    }

    private static async Task<MediaRoot> AddRootAsync(
        MyVidLibDbContext context,
        string absolutePath)
    {
        var root = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Test media",
            AbsolutePath = absolutePath,
            NormalizedAbsolutePath = absolutePath.ToUpperInvariant(),
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = DateTime.UtcNow
        };
        context.MediaRoots.Add(root);
        await context.SaveChangesAsync();
        return root;
    }

    private static MediaScannerService CreateScanner(
        MyVidLibDbContext context,
        TimeProvider timeProvider)
    {
        return new MediaScannerService(
            context,
            new MediaRootPathService(),
            NullLogger<MediaScannerService>.Instance,
            timeProvider);
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"MyVidLib-M1.3-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class TestTimeProvider(DateTimeOffset initialTime) : TimeProvider
    {
        private DateTimeOffset _currentTime = initialTime;

        public override DateTimeOffset GetUtcNow()
        {
            return _currentTime;
        }

        public void Advance(TimeSpan amount)
        {
            _currentTime = _currentTime.Add(amount);
        }
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value)
        {
            report(value);
        }
    }
}
