using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;
using MyVidLib.Infrastructure.Scanning;

namespace MyVidLib.Infrastructure.Tests;

public class MediaRootManagementTests
{
    [Fact]
    public async Task PathService_NormalizesWindowsAndUncPaths()
    {
        var service = new MediaRootPathService();

        var drive = await service.NormalizeAndValidateAsync(
            @"C:/Library/./Movies",
            CancellationToken.None);
        var unc = await service.NormalizeAndValidateAsync(
            @"\\server\share\movies",
            CancellationToken.None);

        Assert.Equal(@"C:\Library\Movies", drive);
        Assert.Equal(@"\\server\share\movies", unc);
    }

    [Fact]
    public async Task PathService_RejectsParentSegmentsAndRelativePaths()
    {
        var service = new MediaRootPathService();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.NormalizeAndValidateAsync(
                @"C:\Library\..\Movies",
                CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.NormalizeAndValidateAsync(
                @"Library\Movies",
                CancellationToken.None));
    }

    [Fact]
    public async Task PathService_ChecksTemporaryDirectoryAvailability()
    {
        var temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            $"MyVidLib-M1.2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            var service = new MediaRootPathService();
            var status = await service.CheckAvailabilityAsync(
                temporaryDirectory,
                CancellationToken.None);

            Assert.Equal(MediaRootAvailabilityStatus.Accessible, status.Status);
        }
        finally
        {
            Directory.Delete(temporaryDirectory);
        }
    }

    [Fact]
    public async Task PathService_SlowProbeTimesOutAndReturnsDiagnostic()
    {
        var service = new MediaRootPathService(
            TimeSpan.FromMilliseconds(20),
            (_, _) =>
            {
                Thread.Sleep(150);
                return new MediaRootAvailabilityProbe(
                    MediaRootAvailabilityStatus.Accessible,
                    MediaRootAvailabilityDiagnostic.NotChecked);
            });

        var probe = await service.CheckAvailabilityAsync(
            @"\\server\share",
            CancellationToken.None);

        Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, probe.Status);
        Assert.Equal(
            MediaRootAvailabilityDiagnostic.NetworkUnavailable,
            probe.Diagnostic);
    }

    [Fact]
    public async Task PathService_FastProbeReturnsItsNormalResult()
    {
        var expected = new MediaRootAvailabilityProbe(
            MediaRootAvailabilityStatus.Accessible,
            MediaRootAvailabilityDiagnostic.NotChecked);
        var service = new MediaRootPathService(
            TimeSpan.FromSeconds(1),
            (_, _) => expected);

        var result = await service.CheckAvailabilityAsync(
            @"C:\fast-probe",
            CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task PathService_TimeoutKeepsBlockedProbeAndWorkerCapacityUntilCompletion()
    {
        var worker = new BlockingFileSystemWorker();
        using var releaseProbes = new ManualResetEventSlim();
        var firstProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thirdProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var fourthProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var probeCalls = 0;
        var root = $@"\\server\timeout-{Guid.NewGuid():N}";
        var service = new MediaRootPathService(
            TimeSpan.FromMilliseconds(80),
            TimeSpan.FromMilliseconds(150),
            (path, _) =>
            {
                var call = Interlocked.Increment(ref probeCalls);
                switch (call)
                {
                    case 1:
                        firstProbeEntered.TrySetResult(true);
                        break;
                    case 2:
                        secondProbeEntered.TrySetResult(true);
                        break;
                    case 3:
                        thirdProbeEntered.TrySetResult(true);
                        break;
                    case 4:
                        fourthProbeEntered.TrySetResult(true);
                        break;
                }

                releaseProbes.Wait();
                return new MediaRootAvailabilityProbe(
                    MediaRootAvailabilityStatus.Accessible,
                    MediaRootAvailabilityDiagnostic.NotChecked);
            },
            worker);

        try
        {
            var firstRequest = service.CheckAvailabilityAsync(
                $@"{root}\first",
                CancellationToken.None);
            await firstProbeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var timedOut = await firstRequest.WaitAsync(TimeSpan.FromSeconds(1));
            Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, timedOut.Status);
            Assert.Equal(
                MediaRootAvailabilityDiagnostic.NetworkUnavailable,
                timedOut.Diagnostic);

            var cooldownResult = await service.CheckAvailabilityAsync(
                $@"{root}\first",
                CancellationToken.None);
            Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, cooldownResult.Status);
            Assert.Equal(1, Volatile.Read(ref probeCalls));

            await Task.Delay(TimeSpan.FromMilliseconds(180));
            var stillActiveResult = await service.CheckAvailabilityAsync(
                $@"{root}\first",
                CancellationToken.None);
            Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, stillActiveResult.Status);
            Assert.Equal(1, Volatile.Read(ref probeCalls));

            var secondRequest = service.CheckAvailabilityAsync(
                $@"{root}\second",
                CancellationToken.None);
            await secondProbeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var thirdRequest = service.CheckAvailabilityAsync(
                $@"{root}\third",
                CancellationToken.None);
            var fourthRequest = service.CheckAvailabilityAsync(
                $@"{root}\fourth",
                CancellationToken.None);

            await Task.Delay(50);
            Assert.False(thirdProbeEntered.Task.IsCompleted);
            Assert.False(fourthProbeEntered.Task.IsCompleted);
            Assert.Equal(2, Volatile.Read(ref probeCalls));
            await Assert.ThrowsAsync<FileSystemWorkerCapacityException>(
                () => service.CheckAvailabilityAsync(
                    $@"{root}\overflow",
                    CancellationToken.None));

            releaseProbes.Set();
            await Task.WhenAll(secondRequest, thirdRequest, fourthRequest)
                .WaitAsync(TimeSpan.FromSeconds(5));

            await Task.Delay(TimeSpan.FromMilliseconds(160));
            var retried = await service.CheckAvailabilityAsync(
                $@"{root}\first",
                CancellationToken.None);
            Assert.Equal(MediaRootAvailabilityStatus.Accessible, retried.Status);
            Assert.Equal(5, Volatile.Read(ref probeCalls));
        }
        finally
        {
            releaseProbes.Set();
        }
    }

    [Fact]
    public async Task PathService_RepeatedTimeoutsDoNotAccumulateProbeTasks()
    {
        var probeCalls = 0;
        var key = $@"\\server\slow-{Guid.NewGuid():N}";
        var service = new MediaRootPathService(
            TimeSpan.FromMilliseconds(20),
            TimeSpan.FromSeconds(1),
            (_, _) =>
            {
                Interlocked.Increment(ref probeCalls);
                Thread.Sleep(150);
                return new MediaRootAvailabilityProbe(
                    MediaRootAvailabilityStatus.Accessible,
                    MediaRootAvailabilityDiagnostic.NotChecked);
            });

        var first = await service.CheckAvailabilityAsync(key, CancellationToken.None);
        var second = await service.CheckAvailabilityAsync(key, CancellationToken.None);
        var third = await service.CheckAvailabilityAsync(key, CancellationToken.None);

        Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, first.Status);
        Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, second.Status);
        Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, third.Status);
        Assert.Equal(1, Volatile.Read(ref probeCalls));
    }

    [Fact]
    public async Task PathService_CancellationWaitsForBlockedProbeToFinish()
    {
        var probeCalls = 0;
        var firstProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var firstProbeFinished = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var releaseFirstProbe = new ManualResetEventSlim();
        var key = $@"\\server\cancelled-{Guid.NewGuid():N}";
        var service = new MediaRootPathService(
            TimeSpan.FromSeconds(10),
            (_, _) =>
            {
                var call = Interlocked.Increment(ref probeCalls);
                if (call == 1)
                {
                    firstProbeEntered.TrySetResult(true);
                    releaseFirstProbe.Wait();
                    firstProbeFinished.TrySetResult(true);
                }
                else
                {
                    Assert.True(firstProbeFinished.Task.IsCompleted);
                    secondProbeEntered.TrySetResult(true);
                }

                return new MediaRootAvailabilityProbe(
                    MediaRootAvailabilityStatus.Accessible,
                    MediaRootAvailabilityDiagnostic.NotChecked);
            });

        using var cancellation = new CancellationTokenSource();
        var firstRequest = service.CheckAvailabilityAsync(key, cancellation.Token);
        await firstProbeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cancellation.Cancel();
        Assert.False(firstRequest.IsCompleted);

        var blockedRequest = await service.CheckAvailabilityAsync(key, CancellationToken.None);
        Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, blockedRequest.Status);
        Assert.Equal(1, Volatile.Read(ref probeCalls));

        releaseFirstProbe.Set();
        await firstProbeFinished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstRequest);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!secondProbeEntered.Task.IsCompleted)
        {
            await service.CheckAvailabilityAsync(key, timeout.Token);
            await Task.Delay(10, timeout.Token);
        }

        await secondProbeEntered.Task;
        Assert.Equal(2, Volatile.Read(ref probeCalls));
    }

    [Fact]
    public async Task PathService_CancellingBlockedProbeDoesNotReleaseWorkerSlot()
    {
        var worker = new BlockingFileSystemWorker();
        using var releaseProbes = new ManualResetEventSlim();
        var firstProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thirdProbeEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var probeCalls = 0;
        var root = $@"\\server\cancelled-worker-{Guid.NewGuid():N}";
        var service = new MediaRootPathService(
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(1),
            (_, _) =>
            {
                var call = Interlocked.Increment(ref probeCalls);
                switch (call)
                {
                    case 1:
                        firstProbeEntered.TrySetResult(true);
                        break;
                    case 2:
                        secondProbeEntered.TrySetResult(true);
                        break;
                    case 3:
                        thirdProbeEntered.TrySetResult(true);
                        break;
                }

                releaseProbes.Wait();
                return new MediaRootAvailabilityProbe(
                    MediaRootAvailabilityStatus.Accessible,
                    MediaRootAvailabilityDiagnostic.NotChecked);
            },
            worker);

        using var cancellation = new CancellationTokenSource();
        try
        {
            var firstRequest = service.CheckAvailabilityAsync(
                $@"{root}\first",
                cancellation.Token);
            await firstProbeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            cancellation.Cancel();
            Assert.False(firstRequest.IsCompleted);

            var secondRequest = service.CheckAvailabilityAsync(
                $@"{root}\second",
                CancellationToken.None);
            await secondProbeEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var thirdRequest = service.CheckAvailabilityAsync(
                $@"{root}\third",
                CancellationToken.None);

            await Task.Delay(50);
            Assert.False(thirdProbeEntered.Task.IsCompleted);
            Assert.Equal(2, Volatile.Read(ref probeCalls));

            releaseProbes.Set();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstRequest);
            await Task.WhenAll(secondRequest, thirdRequest).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(thirdProbeEntered.Task.IsCompletedSuccessfully);
        }
        finally
        {
            releaseProbes.Set();
        }
    }

    [Fact]
    public async Task PathService_CancellationWhileWaitingForWorkerDoesNotStartProbe()
    {
        const int occupiedSlots = 2;
        var enteredProbes = 0;
        var allProbesEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelledWaitProbeCalls = 0;
        using var releaseProbes = new ManualResetEventSlim();
        var service = new MediaRootPathService(
            TimeSpan.FromSeconds(10),
            (path, _) =>
            {
                if (path.EndsWith(@"\waiting", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref cancelledWaitProbeCalls);
                    return new MediaRootAvailabilityProbe(
                        MediaRootAvailabilityStatus.Accessible,
                        MediaRootAvailabilityDiagnostic.NotChecked);
                }

                if (Interlocked.Increment(ref enteredProbes) == occupiedSlots)
                {
                    allProbesEntered.TrySetResult(true);
                }
                releaseProbes.Wait();
                return new MediaRootAvailabilityProbe(
                    MediaRootAvailabilityStatus.Accessible,
                    MediaRootAvailabilityDiagnostic.NotChecked);
            });
        var root = $@"\\server\slots-{Guid.NewGuid():N}";
        var occupiedRequests = Enumerable.Range(0, occupiedSlots)
            .Select(index => service.CheckAvailabilityAsync(
                $@"{root}\{index}",
                CancellationToken.None))
            .ToArray();

        await allProbesEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        using var cancellation = new CancellationTokenSource();
        var waitingRequest = service.CheckAvailabilityAsync(
            $@"{root}\waiting",
            cancellation.Token);
        await Task.Delay(50);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waitingRequest);
        Assert.Equal(0, Volatile.Read(ref cancelledWaitProbeCalls));

        releaseProbes.Set();
        await Task.WhenAll(occupiedRequests).WaitAsync(TimeSpan.FromSeconds(5));

        using var retryTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        MediaRootAvailabilityProbe retriedRequest;
        do
        {
            retriedRequest = await service.CheckAvailabilityAsync(
                $@"{root}\waiting",
                retryTimeout.Token);
            if (retriedRequest.Status != MediaRootAvailabilityStatus.Accessible)
            {
                await Task.Delay(10, retryTimeout.Token);
            }
        }
        while (retriedRequest.Status != MediaRootAvailabilityStatus.Accessible);

        Assert.Equal(MediaRootAvailabilityStatus.Accessible, retriedRequest.Status);
        Assert.Equal(1, Volatile.Read(ref cancelledWaitProbeCalls));
    }

    [Fact]
    public async Task PathService_CancellationIsObservedBeforeStartingProbe()
    {
        var service = new MediaRootPathService();
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.CheckAvailabilityAsync(
                @"C:\Media",
                source.Token));
    }

    [Fact]
    public async Task PathService_NetworkIOExceptionReturnsNetworkDiagnostic()
    {
        var service = new MediaRootPathService(
            TimeSpan.FromSeconds(1),
            (_, _) => throw new IOException("Network unavailable"));

        var probe = await service.CheckAvailabilityAsync(
            @"\\server\blocked-share",
            CancellationToken.None);

        Assert.Equal(MediaRootAvailabilityStatus.Inaccessible, probe.Status);
        Assert.Equal(
            MediaRootAvailabilityDiagnostic.NetworkUnavailable,
            probe.Diagnostic);
    }

    [Fact]
    public async Task RemoveRoot_PreservesMediaFilesAndNullsTheirRootReference()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();

        var now = DateTime.UtcNow;
        var root = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Movies",
            AbsolutePath = @"C:\Media",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = now
        };
        var file = new MediaFile
        {
            Id = Guid.NewGuid(),
            MediaRootId = root.Id,
            RelativePath = @"Movies\example.mkv",
            NormalizedRelativePath = @"MOVIES\EXAMPLE.MKV",
            Name = "example.mkv",
            Extension = ".mkv",
            SizeBytes = 1234,
            AvailabilityStatus = MediaFileAvailabilityStatus.Present,
            LastSeenAt = now,
            LastVerifiedAt = now
        };
        context.AddRange(root, file);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var trackedRoot = await context.MediaRoots.FindAsync(root.Id);
        Assert.NotNull(trackedRoot);
        context.MediaRoots.Remove(trackedRoot);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Null(await context.MediaRoots.FindAsync(root.Id));
        var preservedFile = await context.MediaFiles.FindAsync(file.Id);
        Assert.NotNull(preservedFile);
        Assert.Null(preservedFile.MediaRootId);
    }

    [Fact]
    public async Task Model_UsesNonUniqueAvailabilityIndexAndRequiredName()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        var entity = context.Model.FindEntityType(typeof(MediaRoot));
        Assert.NotNull(entity);
        Assert.False(entity.FindProperty(nameof(MediaRoot.Name))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(MediaRoot.Name))!.GetMaxLength() == 200);
        Assert.False(entity.FindProperty(nameof(MediaRoot.NormalizedAbsolutePath))!.IsNullable);

        Assert.Contains(entity.GetIndexes(), index =>
            index.GetDatabaseName() == "IX_MediaRoots_AvailabilityStatus"
            && !index.IsUnique);
        Assert.Contains(entity.GetIndexes(), index =>
            index.GetDatabaseName() == "UQ_MediaRoots_NormalizedAbsolutePath"
            && index.IsUnique);

        var mediaFile = context.Model.FindEntityType(typeof(MediaFile))!;
        Assert.True(mediaFile.FindProperty(nameof(MediaFile.MediaRootId))!.IsNullable);
        var foreignKey = Assert.Single(mediaFile.GetForeignKeys(), key =>
            key.PrincipalEntityType.ClrType == typeof(MediaRoot));
        Assert.Equal(DeleteBehavior.SetNull, foreignKey.DeleteBehavior);
    }

    [Fact]
    public async Task Model_ProtectsNormalizedAbsolutePathAgainstConcurrentCreation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var now = DateTime.UtcNow;

        context.MediaRoots.Add(new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "First",
            AbsolutePath = @"C:\Media",
            NormalizedAbsolutePath = @"C:\MEDIA",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = now
        });
        await context.SaveChangesAsync();

        context.MediaRoots.Add(new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Second",
            AbsolutePath = @"c:\media",
            NormalizedAbsolutePath = @"C:\MEDIA",
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = now
        });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());
    }

    [Fact]
    public async Task PreviousDatabaseUpgrade_BackfillsNameAndPreservesFiles()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        var previousMigration = context.Database.GetMigrations()
            .Single(migration => migration.EndsWith(
                "_EnforceSeasonSeriesOwnerConsistency",
                StringComparison.Ordinal));
        await context.GetService<IMigrator>().MigrateAsync(previousMigration);

        var rootId = Guid.NewGuid();
        var fileId = Guid.NewGuid();
        await using (var rootCommand = connection.CreateCommand())
        {
            rootCommand.CommandText =
                """
                INSERT INTO MediaRoots
                    (Id, AbsolutePath, AvailabilityStatus, PathCaseMode, CreatedAt, ModifiedAt)
                VALUES
                    ($id, $path, 0, 0, $created, NULL);
                """;
            rootCommand.Parameters.AddWithValue("$id", rootId.ToString());
            rootCommand.Parameters.AddWithValue("$path", @"C:\Media");
            rootCommand.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));
            await rootCommand.ExecuteNonQueryAsync();
        }
        await using (var fileCommand = connection.CreateCommand())
        {
            fileCommand.CommandText =
                """
                INSERT INTO MediaFiles
                    (Id, MediaRootId, MediaWorkId, RelativePath, NormalizedRelativePath,
                     Name, Extension, SizeBytes, AvailabilityStatus, LastSeenAt,
                     LastVerifiedAt, DurationMs)
                VALUES
                    ($id, $rootId, NULL, 'example.mkv', 'EXAMPLE.MKV',
                     'example.mkv', '.mkv', 1234, 0, NULL, NULL, NULL);
                """;
            fileCommand.Parameters.AddWithValue("$id", fileId.ToString());
            fileCommand.Parameters.AddWithValue("$rootId", rootId.ToString());
            await fileCommand.ExecuteNonQueryAsync();
        }

        await context.Database.MigrateAsync();
        context.ChangeTracker.Clear();

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText =
            "SELECT (SELECT COUNT(*) FROM MediaRoots), "
            + "(SELECT COUNT(*) FROM MediaFiles), "
            + "(SELECT COUNT(*) FROM MediaRoots WHERE Name = 'C:\\Media');";
        await using var countReader = await countCommand.ExecuteReaderAsync();
        await countReader.ReadAsync();
        Assert.True(
            countReader.GetInt64(0) == 1
            && countReader.GetInt64(1) == 1
            && countReader.GetInt64(2) == 1,
            $"Root/file counts after migration: {countReader.GetInt64(0)}, "
            + $"{countReader.GetInt64(1)}, named={countReader.GetInt64(2)}");

        await using var upgradedRootCommand = connection.CreateCommand();
        upgradedRootCommand.CommandText =
            "SELECT Name, AbsolutePath FROM MediaRoots WHERE Id = $id;";
        upgradedRootCommand.Parameters.AddWithValue("$id", rootId.ToString());
        await using var rootReader = await upgradedRootCommand.ExecuteReaderAsync();
        Assert.True(await rootReader.ReadAsync());
        Assert.Equal(@"C:\Media", rootReader.GetString(0));
        Assert.Equal(@"C:\Media", rootReader.GetString(1));

        await using var preservedFileCommand = connection.CreateCommand();
        preservedFileCommand.CommandText =
            "SELECT MediaRootId FROM MediaFiles WHERE Id = $id;";
        preservedFileCommand.Parameters.AddWithValue("$id", fileId.ToString());
        var preservedRootId = await preservedFileCommand.ExecuteScalarAsync();
        Assert.Equal(rootId.ToString(), preservedRootId?.ToString());
    }

    private static MyVidLibDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<MyVidLibDbContext>()
            .UseSqlite(connection)
            .Options;
        return new MyVidLibDbContext(options);
    }
}
