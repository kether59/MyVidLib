using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;

namespace MyVidLib.Infrastructure.Tests;

public sealed class MediaIdentificationTests
{
    [Fact]
    public async Task AnalyzeNewFiles_PersistsSuggestionsWithoutCreatingWorksOrAssociations()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var root = await AddRootAsync(context);
        context.MediaFiles.Add(CreateFile(root.Id, "The.Office.US.S02E03.1080p.mkv",
            @"The Office\Season 2\The.Office.US.S02E03.1080p.mkv"));
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var analyzed = await service.AnalyzeNewFilesAsync(100, CancellationToken.None);
        var proposal = await context.MediaIdentificationProposals.SingleAsync();

        Assert.Equal(1, analyzed);
        Assert.Equal(MediaIdentificationStatus.Proposed, proposal.Status);
        Assert.Equal(WorkType.Episode, proposal.SuggestedWorkType);
        Assert.Equal("The Office", proposal.SuggestedSeriesTitle);
        Assert.Equal(2, proposal.SuggestedSeasonNumber);
        Assert.Equal(3, proposal.SuggestedEpisodeNumber);
        Assert.Equal(LocalMediaNameParser.Version, proposal.ParserVersion);
        Assert.Empty(await context.MediaWorks.ToArrayAsync());
        Assert.Empty(await context.MediaFileAssignments.ToArrayAsync());
        Assert.Equal(0, await service.AnalyzeNewFilesAsync(100, CancellationToken.None));
    }

    [Fact]
    public async Task RejectProposal_PreservesPhysicalFileAndDoesNotCreateAnAssociation()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var root = await AddRootAsync(context);
        var file = CreateFile(root.Id, "Interstellar.2014.mkv", "Interstellar.2014.mkv");
        context.MediaFiles.Add(file);
        await context.SaveChangesAsync();
        var service = CreateService(context);
        await service.AnalyzeNewFilesAsync(10, CancellationToken.None);
        var proposal = await context.MediaIdentificationProposals.SingleAsync();

        await service.RejectProposalAsync(proposal.Id, CancellationToken.None);

        Assert.Equal(MediaIdentificationStatus.Rejected, proposal.Status);
        Assert.Equal(file.Id, (await context.MediaFiles.SingleAsync()).Id);
        Assert.Empty(await context.MediaFileAssignments.ToArrayAsync());
    }

    [Fact]
    public async Task AssociateWithExistingWork_UsesManualAssignmentWithoutCreatingAWork()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var root = await AddRootAsync(context);
        var file = CreateFile(root.Id, "unidentified.mkv", "unidentified.mkv");
        var movie = new Movie
        {
            Id = Guid.NewGuid(),
            WorkType = WorkType.Movie,
            Title = "Existing movie",
            CatalogueStatus = CatalogueStatus.Unknown,
            CreatedAt = DateTime.UtcNow
        };
        context.MediaFiles.Add(file);
        context.MediaWorks.Add(movie);
        await context.SaveChangesAsync();
        var service = CreateService(context);
        await service.AnalyzeNewFilesAsync(10, CancellationToken.None);
        var proposal = await context.MediaIdentificationProposals.SingleAsync();

        await service.AssociateWithExistingWorkAsync(
            proposal.Id,
            movie.Id,
            CancellationToken.None);

        var assignment = await context.MediaFileAssignments.SingleAsync();
        Assert.Equal(MatchStatus.Manual, assignment.MatchStatus);
        Assert.Equal(file.Id, assignment.MediaFileId);
        Assert.Equal(movie.Id, assignment.MediaWorkId);
        Assert.Equal(MediaIdentificationStatus.Accepted, proposal.Status);
        Assert.Equal(1, await context.MediaWorks.CountAsync());
    }

    [Fact]
    public async Task CreateMovieAndAssociate_RequiresExplicitActionAndCreatesManualAssignment()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var root = await AddRootAsync(context);
        context.MediaFiles.Add(CreateFile(root.Id, "Interstellar.2014.1080p.mkv",
            "Interstellar.2014.1080p.mkv"));
        await context.SaveChangesAsync();
        var service = CreateService(context);
        await service.AnalyzeNewFilesAsync(10, CancellationToken.None);
        var proposal = await context.MediaIdentificationProposals.SingleAsync();

        await service.CreateMovieAndAssociateAsync(proposal.Id, CancellationToken.None);

        var movie = await context.MediaWorks.OfType<Movie>().SingleAsync();
        var assignment = await context.MediaFileAssignments.SingleAsync();
        Assert.Equal("Interstellar", movie.Title);
        Assert.Equal(2014, movie.ReleaseYear);
        Assert.Equal(MatchStatus.Manual, assignment.MatchStatus);
        Assert.Equal(movie.Id, assignment.MediaWorkId);
        Assert.Equal(MediaIdentificationStatus.Accepted, proposal.Status);
        Assert.Equal(movie.Id, proposal.ResolvedMediaWorkId);
    }

    [Fact]
    public async Task CreateEpisode_WithUnknownSeason_CreatesTechnicalUnknownSeason()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var root = await AddRootAsync(context);
        context.MediaFiles.Add(CreateFile(root.Id, "Naruto Shippuden 145.mkv",
            @"Anime\Naruto Shippuden 145.mkv"));
        await context.SaveChangesAsync();
        var service = CreateService(context);
        await service.AnalyzeNewFilesAsync(10, CancellationToken.None);
        var proposal = await context.MediaIdentificationProposals.SingleAsync();

        await service.CreateEpisodeAndAssociateAsync(
            proposal.Id,
            new NewEpisodeResolutionDto(
                "Naruto Shippuden 145",
                null,
                "Naruto Shippuden",
                SeasonKind.Unknown,
                null,
                145,
                EpisodeType.Standard),
            CancellationToken.None);

        var episode = await context.MediaWorks.OfType<Episode>().SingleAsync();
        var season = await context.Seasons.SingleAsync();
        Assert.Equal(WorkType.Series, (await context.MediaWorks.SingleAsync(
            work => work.Id == episode.SeriesWorkId)).WorkType);
        Assert.Equal(SeasonKind.Unknown, season.SeasonKind);
        Assert.Null(season.SeasonNumber);
        Assert.Equal(season.Id, episode.SeasonId);
        Assert.Equal(145, episode.InternalEpisodeNumber);
        Assert.Single(await context.MediaFileAssignments.ToArrayAsync());
    }

    [Fact]
    public async Task AssociateWithExistingWork_RejectsSeriesAsDirectFileTarget()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        var root = await AddRootAsync(context);
        var file = CreateFile(root.Id, "Example.2020.mkv", "Example.2020.mkv");
        context.MediaFiles.Add(file);
        var series = new Series
        {
            Id = Guid.NewGuid(),
            WorkType = WorkType.Series,
            Title = "Example",
            CatalogueStatus = CatalogueStatus.Unknown,
            CreatedAt = DateTime.UtcNow
        };
        context.MediaWorks.Add(series);
        await context.SaveChangesAsync();
        var service = CreateService(context);
        await service.AnalyzeNewFilesAsync(10, CancellationToken.None);
        var proposal = await context.MediaIdentificationProposals.SingleAsync();

        await Assert.ThrowsAsync<MediaIdentificationValidationException>(() =>
            service.AssociateWithExistingWorkAsync(
                proposal.Id,
                series.Id,
                CancellationToken.None));

        Assert.Empty(await context.MediaFileAssignments.ToArrayAsync());
        Assert.Equal(MediaIdentificationStatus.Proposed, proposal.Status);
    }

    [Fact]
    public async Task Migration_MovesLegacyMediaWorkIdToManualAssignmentBeforeDroppingColumn()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync("20261203211152_AddMediaRootScanSnapshots");
        var rootId = Guid.NewGuid();
        var movieId = Guid.NewGuid();
        var fileId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO MediaRoots
                (Id, Name, AbsolutePath, NormalizedAbsolutePath, AvailabilityStatus,
                 PathCaseMode, CreatedAt)
            VALUES
                ({rootId}, {"Legacy root"}, {"C:\\Legacy"}, {"C:\\LEGACY"}, {0}, {0}, {now});
            """);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO MediaWorks
                (Id, WorkType, Title, CatalogueStatus, CreatedAt, IsArchived)
            VALUES
                ({movieId}, {(int)WorkType.Movie}, {"Legacy movie"},
                 {(int)CatalogueStatus.Unknown}, {now}, {false});
            """);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO MediaFiles
                (Id, MediaRootId, MediaWorkId, RelativePath, NormalizedRelativePath,
                 Name, Extension, SizeBytes, AvailabilityStatus, LastSeenAt,
                 LastVerifiedAt, ConsecutiveMissingScans)
            VALUES
                ({fileId}, {rootId}, {movieId}, {"legacy.mkv"}, {"LEGACY.MKV"},
                 {"legacy.mkv"}, {".mkv"}, {100L}, {(int)MediaFileAvailabilityStatus.Present},
                 {now}, {now}, {0});
            """);

        await context.Database.MigrateAsync();
        context.ChangeTracker.Clear();
        var migratedAssignment = await context.MediaFileAssignments.SingleAsync();

        Assert.Equal(fileId, migratedAssignment.MediaFileId);
        Assert.Equal(movieId, migratedAssignment.MediaWorkId);
        Assert.Equal(MatchStatus.Manual, migratedAssignment.MatchStatus);
        Assert.False(await ColumnExistsAsync(context, "MediaFiles", "MediaWorkId"));
    }

    private static MediaIdentificationService CreateService(MyVidLibDbContext context)
    {
        return new MediaIdentificationService(
            new EfMediaIdentificationRepository(context, TimeProvider.System),
            TimeProvider.System);
    }

    private static async Task<MediaRoot> AddRootAsync(MyVidLibDbContext context)
    {
        var root = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Identification test root",
            AbsolutePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
            NormalizedAbsolutePath = Guid.NewGuid().ToString("N"),
            AvailabilityStatus = MediaRootAvailabilityStatus.Accessible,
            PathCaseMode = PathCaseMode.Insensitive,
            CreatedAt = DateTime.UtcNow
        };
        context.MediaRoots.Add(root);
        await context.SaveChangesAsync();
        return root;
    }

    private static MediaFile CreateFile(Guid rootId, string name, string relativePath) =>
        new()
        {
            Id = Guid.NewGuid(),
            MediaRootId = rootId,
            RelativePath = relativePath,
            NormalizedRelativePath = relativePath.ToUpperInvariant(),
            Name = name,
            Extension = Path.GetExtension(name),
            SizeBytes = 1024,
            AvailabilityStatus = MediaFileAvailabilityStatus.Present,
            LastSeenAt = DateTime.UtcNow,
            LastVerifiedAt = DateTime.UtcNow
        };

    private static async Task<bool> ColumnExistsAsync(
        MyVidLibDbContext context,
        string table,
        string column)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"PRAGMA table_info(\"{table}\")";
        if (command.Connection?.State != System.Data.ConnectionState.Open)
        {
            await command.Connection!.OpenAsync();
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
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
}
