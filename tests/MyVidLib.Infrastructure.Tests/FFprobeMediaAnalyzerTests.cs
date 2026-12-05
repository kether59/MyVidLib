using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.Tests;

[CollectionDefinition("FFprobe analyzer", DisableParallelization = true)]
public sealed class FFprobeAnalyzerCollection
{
}

[Collection("FFprobe analyzer")]
public class FFprobeMediaAnalyzerTests
{
    [Fact]
    public async Task SuccessfulResult_IsPersistedAndFailureRetainsLastSuccessAndDuration()
    {
        await using var fixture = await Fixture.CreateAsync();

        var first = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);
        Assert.Equal(MediaTechnicalRequestStatus.Succeeded, first.Status);

        await using (var context = fixture.Factory.CreateDbContext())
        {
            var file = await context.MediaFiles
                .Include(mediaFile => mediaFile.TechnicalAnalysis)
                .ThenInclude(analysis => analysis!.Streams)
                .Include(mediaFile => mediaFile.TechnicalAttempt)
                .SingleAsync(mediaFile => mediaFile.Id == fixture.MediaFileId);
            Assert.Equal(90_250L, file.DurationMs);
            Assert.Equal(3, file.TechnicalAnalysis!.StreamCount);
            Assert.Equal(3, file.TechnicalAnalysis.Streams.Count);
            Assert.Contains(file.TechnicalAnalysis.Streams, stream => stream is MediaVideoStream);
            Assert.Contains(file.TechnicalAnalysis.Streams, stream => stream is MediaAudioStream);
            Assert.Contains(file.TechnicalAnalysis.Streams, stream => stream is MediaSubtitleStream);
            Assert.Equal(MediaTechnicalAttemptStatus.Succeeded, file.TechnicalAttempt!.Status);
            Assert.Equal(0, await context.MediaWorks.CountAsync());
        }

        fixture.Runner.FailMedia = true;
        var second = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);
        Assert.Equal(MediaTechnicalRequestStatus.Failed, second.Status);

        await using (var context = fixture.Factory.CreateDbContext())
        {
            var file = await context.MediaFiles
                .Include(mediaFile => mediaFile.TechnicalAnalysis)
                .ThenInclude(analysis => analysis!.Streams)
                .Include(mediaFile => mediaFile.TechnicalAttempt)
                .SingleAsync(mediaFile => mediaFile.Id == fixture.MediaFileId);
            Assert.Equal(90_250L, file.DurationMs);
            Assert.Equal(3, file.TechnicalAnalysis!.StreamCount);
            Assert.Equal(3, file.TechnicalAnalysis.Streams.Count);
            Assert.Equal("h264", file.TechnicalAnalysis.Streams
                .OfType<MediaVideoStream>().Single().CodecName);
            Assert.Equal(MediaTechnicalAttemptStatus.Failed, file.TechnicalAttempt!.Status);
            Assert.NotNull(file.TechnicalAttempt.LastSucceededAt);
            Assert.Equal(2, file.TechnicalAttempt.AttemptCount);
        }
    }

    [Fact]
    public async Task FailedSnapshotReplacement_RollsBackAndRetainsLastSuccessfulStreams()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);

        fixture.Runner.MediaHandler = (_, _) =>
        {
            var duplicateStreamIndex = FakeProcessRunner.SuccessResult.StandardOutput
                .Replace("\"index\": 2", "\"index\": 1", StringComparison.Ordinal);
            return Task.FromResult(FakeProcessRunner.SuccessResult with
            {
                StandardOutput = duplicateStreamIndex
            });
        };
        var failed = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);

        Assert.Equal(MediaTechnicalRequestStatus.Failed, failed.Status);
        await using var context = fixture.Factory.CreateDbContext();
        var file = await context.MediaFiles
            .Include(mediaFile => mediaFile.TechnicalAnalysis)
            .ThenInclude(analysis => analysis!.Streams)
            .Include(mediaFile => mediaFile.TechnicalAttempt)
            .SingleAsync(mediaFile => mediaFile.Id == fixture.MediaFileId);
        Assert.Equal(90_250L, file.DurationMs);
        Assert.Equal(3, file.TechnicalAnalysis!.StreamCount);
        Assert.Equal(3, file.TechnicalAnalysis.Streams.Count);
        Assert.Equal("h264", file.TechnicalAnalysis.Streams
            .OfType<MediaVideoStream>().Single().CodecName);
        Assert.Equal(MediaTechnicalAttemptStatus.Failed, file.TechnicalAttempt!.Status);
    }

    [Fact]
    public async Task AnalyzeEligible_SkipsUnchangedFilesAndReanalyzesChangedSizeOrToolVersion()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);
        Assert.Equal(1, fixture.Runner.MediaRunCount);
        await using (var context = fixture.Factory.CreateDbContext())
        {
            var analysis = await context.MediaTechnicalAnalyses
                .SingleAsync(entry => entry.MediaFileId == fixture.MediaFileId);
            var currentFile = new FileInfo(fixture.MediaPath);
            Assert.Equal(currentFile.Length, analysis.SourceSizeBytes);
            Assert.Equal(currentFile.LastWriteTimeUtc.Ticks, analysis.SourceLastModifiedAt!.Value.Ticks);
            Assert.Equal("test-1.0", analysis.FFprobeVersion);
        }

        var skipped = await fixture.Service.AnalyzeEligibleAsync(null, CancellationToken.None);
        Assert.Equal(0, skipped);
        Assert.Equal(1, fixture.Runner.MediaRunCount);

        await File.AppendAllTextAsync(fixture.MediaPath, "changed");
        var afterSizeChange = await fixture.Service.AnalyzeEligibleAsync(null, CancellationToken.None);
        Assert.Equal(1, afterSizeChange);
        Assert.Equal(2, fixture.Runner.MediaRunCount);

        File.SetLastWriteTimeUtc(fixture.MediaPath, DateTime.UtcNow.AddMinutes(-10));
        var afterModifiedTimeChange = await fixture.Service.AnalyzeEligibleAsync(
            null, CancellationToken.None);
        Assert.Equal(1, afterModifiedTimeChange);
        Assert.Equal(3, fixture.Runner.MediaRunCount);

        fixture.Runner.Version = "test-2.0";
        var afterVersionChange = await fixture.Service.AnalyzeEligibleAsync(null, CancellationToken.None);
        Assert.Equal(1, afterVersionChange);
        Assert.Equal(4, fixture.Runner.MediaRunCount);
    }

    [Fact]
    public async Task FileChangedDuringAnalysis_IsRejectedWithoutCreatingSnapshot()
    {
        await using var fixture = await Fixture.CreateAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Runner.MediaHandler = async (_, cancellationToken) =>
        {
            started.TrySetResult();
            await finish.Task.WaitAsync(cancellationToken);
            return FakeProcessRunner.SuccessResult;
        };

        var analysis = fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await File.AppendAllTextAsync(fixture.MediaPath, "modified during probe");
        finish.TrySetResult();

        var result = await analysis;

        Assert.Equal(MediaTechnicalRequestStatus.Failed, result.Status);
        await using var context = fixture.Factory.CreateDbContext();
        Assert.Null(await context.MediaTechnicalAnalyses
            .SingleOrDefaultAsync(entry => entry.MediaFileId == fixture.MediaFileId));
        Assert.Equal(MediaTechnicalAttemptStatus.FileChangedDuringAnalysis,
            (await context.MediaTechnicalAttempts.SingleAsync()).Status);
    }

    [Fact]
    public async Task FailedAttempt_IsRetriedOnlyAfterBackoffOrManualRequest()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Runner.FailMedia = true;
        var failed = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);
        Assert.Equal(MediaTechnicalRequestStatus.Failed, failed.Status);

        fixture.Runner.FailMedia = false;
        var automatic = await fixture.Service.AnalyzeEligibleAsync(null, CancellationToken.None);
        Assert.Equal(0, automatic);
        Assert.Equal(1, fixture.Runner.MediaRunCount);

        var manual = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);
        Assert.Equal(MediaTechnicalRequestStatus.Succeeded, manual.Status);
        Assert.Equal(2, fixture.Runner.MediaRunCount);
    }

    [Theory]
    [InlineData(193, "FFPROBE_ARCHITECTURE_INCOMPATIBLE")]
    [InlineData(216, "FFPROBE_ARCHITECTURE_INCOMPATIBLE")]
    [InlineData(8, "FFPROBE_CANNOT_START")]
    public async Task AnalyzeAsync_ClassifiesNativeStartErrors(
        int nativeErrorCode,
        string expectedErrorCode)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Runner.VersionErrorCode = nativeErrorCode;

        var result = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileId, true, null, CancellationToken.None);

        Assert.Equal(MediaTechnicalRequestStatus.Failed, result.Status);
        await using var context = fixture.Factory.CreateDbContext();
        var attempt = await context.MediaTechnicalAttempts.SingleAsync();
        Assert.Equal(MediaTechnicalAttemptStatus.ToolUnavailable, attempt.Status);
        Assert.Equal(expectedErrorCode, attempt.ErrorCode);
    }

    [Fact]
    public async Task Queue_IsBoundedAndCancellationWaitsForProcessTermination()
    {
        await using var fixture = await Fixture.CreateAsync(fileCount: 4);
        var secondProcessStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fourthProcessStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var activeProcesses = 0;
        var maximumProcesses = 0;
        fixture.Runner.MediaHandler = async (path, cancellationToken) =>
        {
            var current = Interlocked.Increment(ref activeProcesses);
            UpdateMaximum(ref maximumProcesses, current);
            if (current == 2)
            {
                secondProcessStarted.TrySetResult();
            }

            if (path == fixture.MediaPaths[3])
            {
                fourthProcessStarted.TrySetResult();
            }

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return FakeProcessRunner.SuccessResult;
            }
            catch (OperationCanceledException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                throw;
            }
            finally
            {
                Interlocked.Decrement(ref activeProcesses);
            }
        };

        var firstRequests = fixture.MediaFileIds
            .Select(id => fixture.Service.AnalyzeAsync(id, true, null, CancellationToken.None))
            .ToArray();
        await secondProcessStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var duplicate = await fixture.Service.AnalyzeAsync(
            fixture.MediaFileIds[0], true, null, CancellationToken.None);
        var saturated = await fixture.Service.AnalyzeAsync(
            Guid.NewGuid(), true, null, CancellationToken.None);

        Assert.Equal(MediaTechnicalRequestStatus.AlreadyActive, duplicate.Status);
        Assert.Equal(MediaTechnicalRequestStatus.Saturated, saturated.Status);

        fixture.Service.Cancel(fixture.MediaFileIds[2]);
        var queuedCancellation = await firstRequests[2].WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(MediaTechnicalRequestStatus.Cancelled, queuedCancellation.Status);

        fixture.Service.Cancel(fixture.MediaFileIds[0]);
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        Assert.Equal(2, fixture.Runner.MediaRunCount);
        await fourthProcessStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        fixture.Service.Cancel(fixture.MediaFileIds[1]);
        fixture.Service.Cancel(fixture.MediaFileIds[3]);
        var results = await Task.WhenAll(firstRequests).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(results, result => Assert.Equal(MediaTechnicalRequestStatus.Cancelled, result.Status));
        Assert.Equal(2, maximumProcesses);
    }

    [Fact]
    public async Task RecoverInterruptedAttempts_MakesAttemptRetryableWithoutStartingAnalysis()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var context = fixture.Factory.CreateDbContext())
        {
            context.MediaTechnicalAttempts.Add(new MediaTechnicalAttempt
            {
                Id = Guid.NewGuid(),
                MediaFileId = fixture.MediaFileId,
                Status = MediaTechnicalAttemptStatus.InProgress,
                LastAttemptAt = DateTime.UtcNow,
                AttemptCount = 1
            });
            await context.SaveChangesAsync();
        }

        await fixture.Service.RecoverInterruptedAttemptsAsync(CancellationToken.None);

        await using var verify = fixture.Factory.CreateDbContext();
        var attempt = await verify.MediaTechnicalAttempts.SingleAsync();
        Assert.Equal(MediaTechnicalAttemptStatus.PendingRetry, attempt.Status);
        Assert.Equal("PROCESS_INTERRUPTED", attempt.ErrorCode);
        Assert.Equal(0, fixture.Runner.MediaRunCount);
    }

    private static void UpdateMaximum(ref int maximum, int value)
    {
        int observed;
        do
        {
            observed = maximum;
            if (observed >= value)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref maximum, value, observed) != observed);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _directory;

        private Fixture(
            string directory,
            TestDbContextFactory factory,
            FakeProcessRunner runner,
            Guid[] mediaFileIds,
            string[] mediaPaths)
        {
            _directory = directory;
            Factory = factory;
            Runner = runner;
            MediaFileIds = mediaFileIds;
            MediaPaths = mediaPaths;
            MediaFileId = mediaFileIds[0];
            MediaPath = mediaPaths[0];
            Service = new FFprobeMediaAnalyzer(
                factory,
                runner,
                new FFprobeJsonParser(),
                new FFprobePathResolver("Production", directory),
                NullLogger<FFprobeMediaAnalyzer>.Instance,
                TimeProvider.System,
                TimeSpan.FromSeconds(10));
        }

        public TestDbContextFactory Factory { get; }
        public FakeProcessRunner Runner { get; }
        public IMediaTechnicalAnalysisService Service { get; }
        public Guid[] MediaFileIds { get; }
        public string[] MediaPaths { get; }
        public Guid MediaFileId { get; }
        public string MediaPath { get; }

        public static async Task<Fixture> CreateAsync(int fileCount = 1)
        {
            var directory = Path.Combine(
                Path.GetTempPath(), $"MyVidLib analyzer-日本語 {Guid.NewGuid():N}");
            var mediaRootPath = Path.Combine(directory, "library");
            Directory.CreateDirectory(mediaRootPath);

            var executable = OperatingSystem.IsWindows()
                ? Path.Combine(directory, "Tools", "ffprobe", "win-x64", "ffprobe.exe")
                : Path.Combine(directory, "Tools", "ffprobe", "linux-arm64", "ffprobe");
            Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
            await File.WriteAllTextAsync(executable, "fake ffprobe");
            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(
                    executable,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            var databasePath = Path.Combine(directory, "test.db");
            var factory = new TestDbContextFactory(databasePath);
            var mediaFileIds = Enumerable.Range(0, fileCount).Select(_ => Guid.NewGuid()).ToArray();
            var mediaPaths = mediaFileIds
                .Select((_, index) => Path.Combine(mediaRootPath, $"episode {index + 1}.mkv"))
                .ToArray();
            foreach (var path in mediaPaths)
            {
                await File.WriteAllTextAsync(path, "test media file");
            }

            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync();
            var now = DateTime.UtcNow;
            var root = new MediaRoot
            {
                Id = Guid.NewGuid(),
                Name = "Test media",
                AbsolutePath = mediaRootPath,
                NormalizedAbsolutePath = mediaRootPath.ToUpperInvariant(),
                AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
                PathCaseMode = PathCaseMode.Sensitive,
                CreatedAt = now
            };
            context.MediaRoots.Add(root);
            for (var index = 0; index < fileCount; index++)
            {
                var info = new FileInfo(mediaPaths[index]);
                context.MediaFiles.Add(new MediaFile
                {
                    Id = mediaFileIds[index],
                    MediaRootId = root.Id,
                    RelativePath = Path.GetFileName(mediaPaths[index]),
                    NormalizedRelativePath = Path.GetFileName(mediaPaths[index]).ToUpperInvariant(),
                    Name = Path.GetFileName(mediaPaths[index]),
                    Extension = ".mkv",
                    SizeBytes = info.Length,
                    SourceLastModifiedAt = info.LastWriteTimeUtc,
                    AvailabilityStatus = MediaFileAvailabilityStatus.Present
                });
            }

            await context.SaveChangesAsync();
            var runner = new FakeProcessRunner();
            return new Fixture(directory, factory, runner, mediaFileIds, mediaPaths);
        }

        public async ValueTask DisposeAsync()
        {
            await Task.Delay(25);
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
    }

    private sealed class TestDbContextFactory(string databasePath) : IDbContextFactory<MyVidLibDbContext>
    {
        private readonly DbContextOptions<MyVidLibDbContext> _options =
            new DbContextOptionsBuilder<MyVidLibDbContext>()
                .UseSqlite($"Data Source={databasePath};Default Timeout=10;Pooling=False")
                .Options;

        public MyVidLibDbContext CreateDbContext() => new(_options);

        public Task<MyVidLibDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }
    }

    private sealed class FakeProcessRunner : IFFprobeProcessRunner
    {
        public static readonly FFprobeProcessResult SuccessResult = new(
            0,
            """
            {
              "format": {
                "format_name": "matroska",
                "format_long_name": "Matroska",
                "duration": "90.250",
                "bit_rate": "1250000"
              },
              "streams": [
                {
                  "index": 0,
                  "codec_type": "video",
                  "codec_name": "h264",
                  "width": 1920,
                  "height": 1080,
                  "disposition": { "default": 1 }
                },
                {
                  "index": 1,
                  "codec_type": "audio",
                  "codec_name": "aac",
                  "channels": 2,
                  "tags": { "language": "jpn" }
                },
                {
                  "index": 2,
                  "codec_type": "subtitle",
                  "codec_name": "subrip",
                  "tags": { "language": "eng" }
                }
              ]
            }
            """,
            string.Empty,
            "test-1.0");

        private int _mediaRunCount;

        public bool FailMedia { get; set; }
        public int? VersionErrorCode { get; set; }
        public string Version { get; set; } = "test-1.0";
        public int MediaRunCount => Volatile.Read(ref _mediaRunCount);
        public Func<string, CancellationToken, Task<FFprobeProcessResult>>? MediaHandler { get; set; }

        public async Task<FFprobeProcessResult> RunAsync(
            string executablePath,
            string mediaPath,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(mediaPath))
            {
                if (VersionErrorCode is int nativeErrorCode)
                {
                    throw new Win32Exception(nativeErrorCode);
                }

                return new FFprobeProcessResult(
                    0, $"ffprobe version {Version}", string.Empty, Version);
            }

            Interlocked.Increment(ref _mediaRunCount);
            if (MediaHandler is not null)
            {
                return await MediaHandler(mediaPath, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return FailMedia
                ? new FFprobeProcessResult(7, string.Empty, "test failure", Version)
                : SuccessResult with { RealVersion = Version };
        }
    }
}
