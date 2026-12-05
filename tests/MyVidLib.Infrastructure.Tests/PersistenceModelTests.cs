using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;

namespace MyVidLib.Infrastructure.Tests;

public class PersistenceModelTests
{
    [Fact]
    public void Model_LoadsConfigurationsAndAllPersistenceEntities()
    {
        using var context = CreateContext(new SqliteConnection("Data Source=:memory:"));
        var model = context.Model;

        var expectedEntities = new[]
        {
            typeof(MediaFile), typeof(MediaFileAssignment), typeof(MediaFileDuplicate),
            typeof(MediaRoot), typeof(Season), typeof(MediaWork), typeof(User),
            typeof(WatchProgress), typeof(Provider), typeof(MediaWorkMetadata),
            typeof(SeasonMetadata), typeof(MediaScan), typeof(MediaScanScope),
            typeof(MediaScanError), typeof(ApplicationSettings), typeof(UserSettings),
            typeof(ProviderSettings), typeof(MediaTechnicalAnalysis),
            typeof(MediaTechnicalAttempt), typeof(MediaStream),
            typeof(MediaVideoStream), typeof(MediaAudioStream),
            typeof(MediaSubtitleStream)
        };

        Assert.All(expectedEntities, type => Assert.NotNull(model.FindEntityType(type)));

        var mediaFile = model.FindEntityType(typeof(MediaFile))!;
        Assert.Contains(mediaFile.GetIndexes(), index =>
            index.GetDatabaseName() == "UQ_MediaFiles_Root_RelativePath" && index.IsUnique);

        var mediaRoot = model.FindEntityType(typeof(MediaRoot))!;
        Assert.Contains(mediaRoot.GetIndexes(), index =>
            index.GetDatabaseName() == "UQ_MediaRoots_AbsolutePath" && index.IsUnique);

        var assignments = model.FindEntityType(typeof(MediaFileAssignment))!;
        Assert.Contains(assignments.GetIndexes(), index =>
            index.GetDatabaseName() == "UX_MediaFileAssignments_Work_PrimaryActive"
            && index.IsUnique
            && index.GetFilter() == "\"Role\" = 0 AND \"IsArchived\" = 0");
        Assert.Contains(assignments.GetIndexes(), index =>
            index.GetDatabaseName() == "UX_MediaFileAssignments_File_PrimaryActive" && index.IsUnique);
        Assert.Contains(assignments.GetForeignKeys(), foreignKey =>
            foreignKey.Properties.Single().Name == nameof(MediaFileAssignment.MediaWorkId));

        var duplicates = model.FindEntityType(typeof(MediaFileDuplicate))!;
        Assert.Contains(duplicates.GetIndexes(), index =>
            index.GetDatabaseName() == "UQ_MediaFileDuplicates_DuplicateFile_ConfirmedActive"
            && index.IsUnique
            && index.GetFilter() == "\"MatchStatus\" = 1 AND \"IsArchived\" = 0");

        var episode = model.FindEntityType(typeof(Episode))!;
        Assert.False(episode.FindProperty(nameof(Episode.SeasonId))!.IsNullable);
        Assert.Contains(episode.GetForeignKeys(), foreignKey =>
            foreignKey.Properties.Single().Name == nameof(Episode.SeasonId)
            && foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.DoesNotContain(model.FindEntityType(typeof(Season))!.GetProperties(), property =>
            property.IsShadowProperty() && property.Name == "SeriesId");

        Assert.Equal(WorkType.Movie, model.FindEntityType(typeof(Movie))!.GetDiscriminatorValue());
        Assert.Equal(WorkType.Series, model.FindEntityType(typeof(Series))!.GetDiscriminatorValue());
        Assert.Equal(WorkType.Episode, episode.GetDiscriminatorValue());

        var mediaWork = model.FindEntityType(typeof(MediaWork))!;
        Assert.DoesNotContain(mediaWork.GetProperties(), property =>
            property.IsShadowProperty() && property.Name == "SeriesId");

        var stream = model.FindEntityType(typeof(MediaStream))!;
        var videoStream = model.FindEntityType(typeof(MediaVideoStream))!;
        var streamTable = StoreObjectIdentifier.Table("MediaStreams", null);
        Assert.Equal("BitRate", videoStream.FindProperty(nameof(MediaStream.BitRate))!
            .GetColumnName(streamTable));
        Assert.DoesNotContain(videoStream.GetProperties(), property =>
            property.Name == "MediaVideoStream_BitRate");
        Assert.NotNull(stream.FindProperty(nameof(MediaStream.BitRate)));
    }

    [Fact]
    public async Task StreamBitRateMigration_PreservesAudioAndVideoValues()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync("20261205060235_M15_TechnicalMediaAnalysis");
        var data = await SeedWorksAndFiles(context, includeEpisode: false);
        var analysis = new MediaTechnicalAnalysis
        {
            Id = Guid.NewGuid(),
            MediaFileId = data.FirstFile.Id,
            MediaFile = data.FirstFile,
            FFprobeVersion = "test",
            SucceededAt = DateTime.UtcNow
        };
        context.MediaTechnicalAnalyses.Add(analysis);
        await context.SaveChangesAsync();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "MediaStreams"
                ("Id", "MediaTechnicalAnalysisId", "StreamIndex", "StreamType", "BitRate",
                 "MediaVideoStream_BitRate")
            VALUES
                ({Guid.NewGuid()}, {analysis.Id}, 0, 0, NULL, 4000000),
                ({Guid.NewGuid()}, {analysis.Id}, 1, 1, 192000, NULL);
            """);
        context.ChangeTracker.Clear();

        await context.Database.MigrateAsync();
        context.ChangeTracker.Clear();
        var bitRates = await context.MediaStreams
            .OrderBy(stream => stream.StreamIndex)
            .Select(stream => stream.BitRate)
            .ToArrayAsync();

        Assert.Equal(new long?[] { 4_000_000, 192_000 }, bitRates);
    }

    [Fact]
    public async Task M15Migration_PreservesLongDurationValuesFromExistingDatabase()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync("20261204171520_M14_LocalIdentification");
        var data = await SeedWorksAndFiles(context, includeEpisode: false);
        data.FirstFile.DurationMs = 3_500_000_000;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await context.Database.MigrateAsync();
        context.ChangeTracker.Clear();

        var duration = await context.MediaFiles
            .Where(file => file.Id == data.FirstFile.Id)
            .Select(file => file.DurationMs)
            .SingleAsync();
        Assert.Equal(3_500_000_000L, duration);
    }

    [Fact]
    public async Task FreshDatabase_MigratesAndEnforcesSqliteConstraints()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync();
        var data = await SeedWorksAndFiles(context);

        await AssertAllModelTablesCreated(context, connection);
        await AssertTriggersCreated(connection);
        await AssertIndexesCreated(connection);
        context.ChangeTracker.Clear();
        var materialized = await context.MediaWorks.OrderBy(work => work.WorkType).ToListAsync();
        Assert.Collection(
            materialized,
            work => Assert.IsType<Movie>(work),
            work => Assert.IsType<Series>(work),
            work => Assert.IsType<Episode>(work));

        await AssertEpisodeSeasonRequired(connection);
        await AssertEpisodeSeasonBelongsToSeries(context, connection, data);
        await AssertSeriesCannotHaveAssignments(connection, data);
        await AssertActivePrimaryAssignmentIndexes(context, data);
        await AssertMultipleConfirmedCopies(context, data);
        await AssertForeignKeysEnabled(connection);
    }

    [Fact]
    public async Task ExistingDatabase_UpgradesFromPreviousMigrationAndPreservesData()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync();
        var data = await SeedWorksAndFiles(context, includeEpisode: false);
        var savedMovieId = data.Movie.Id;

        await AssertTriggersCreated(connection);
        context.ChangeTracker.Clear();
        Assert.NotNull(await context.Set<Movie>().FindAsync(savedMovieId));

        context.MediaFileAssignments.Add(CreatePrimaryAssignment(data.Series.Id, data.FirstFile.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task SeasonOwnerUpdate_RejectsIncompatibleEpisodesAndAllowsValidChanges()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync();
        var data = await SeedWorksAndFiles(context);
        var otherSeries = CreateSeries(DateTime.UtcNow);
        var emptySeason = new Season
        {
            Id = Guid.NewGuid(),
            SeriesWorkId = data.Series.Id,
            Series = data.Series,
            SeasonKind = SeasonKind.Normal,
            SeasonNumber = 2,
            SortOrder = 2,
            Title = "Season 2",
            CreatedAt = DateTime.UtcNow
        };
        context.AddRange(otherSeries, emptySeason);
        await context.SaveChangesAsync();

        await UpdateSeasonOwner(connection, emptySeason.Id, otherSeries.Id);
        Assert.Equal(otherSeries.Id, await ReadSeasonOwner(connection, emptySeason.Id));

        await UpdateSeasonOwner(connection, data.Season.Id, data.Series.Id);
        Assert.Equal(data.Series.Id, await ReadSeasonOwner(connection, data.Season.Id));

        var exception = await Assert.ThrowsAsync<SqliteException>(
            () => UpdateSeasonOwner(connection, data.Season.Id, otherSeries.Id));
        Assert.Contains(
            "Season cannot be reassigned while episodes belong to another series",
            exception.Message,
            StringComparison.Ordinal);
        Assert.Equal(data.Series.Id, await ReadSeasonOwner(connection, data.Season.Id));
    }

    private static MyVidLibDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<MyVidLibDbContext>()
            .UseSqlite(connection)
            .Options;
        return new MyVidLibDbContext(options);
    }

    private static async Task<SeedData> SeedWorksAndFiles(
        MyVidLibDbContext context,
        bool includeEpisode = true)
    {
        var now = DateTime.UtcNow;
        var movie = CreateMovie(now);
        var series = CreateSeries(now);
        var season = new Season
        {
            Id = Guid.NewGuid(),
            SeriesWorkId = series.Id,
            Series = series,
            SeasonKind = SeasonKind.Normal,
            SeasonNumber = 1,
            SortOrder = 1,
            Title = "Season 1",
            CreatedAt = now
        };
        var episode = new Episode
        {
            Id = Guid.NewGuid(),
            WorkType = WorkType.Episode,
            SeriesWorkId = series.Id,
            SeasonId = season.Id,
            Season = season,
            CreatedAt = now
        };
        var root = new MediaRoot
        {
            Id = Guid.NewGuid(),
            Name = "Media",
            AbsolutePath = "C:\\media",
            CreatedAt = now
        };
        var firstFile = CreateFile(root.Id, "first.mkv");
        var secondFile = CreateFile(root.Id, "second.mkv");

        context.AddRange(movie, series, season, root, firstFile, secondFile);
        if (includeEpisode)
        {
            context.Add(episode);
        }

        await context.SaveChangesAsync();
        return new SeedData(movie, series, season, episode, root, firstFile, secondFile);
    }

    private static Movie CreateMovie(DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        WorkType = WorkType.Movie,
        CreatedAt = now
    };

    private static Series CreateSeries(DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        WorkType = WorkType.Series,
        CreatedAt = now
    };

    private static MediaFile CreateFile(Guid rootId, string name) => new()
    {
        Id = Guid.NewGuid(),
        MediaRootId = rootId,
        RelativePath = name,
        NormalizedRelativePath = name,
        Name = name,
        Extension = ".mkv"
    };

    private static MediaFileAssignment CreatePrimaryAssignment(Guid workId, Guid fileId) => new()
    {
        Id = Guid.NewGuid(),
        MediaWorkId = workId,
        MediaFileId = fileId,
        Role = AssignmentRole.Primary,
        MatchStatus = MatchStatus.Confirmed,
        AssociatedAt = DateTime.UtcNow
    };

    private static async Task AssertEpisodeSeasonRequired(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "MediaWorks" ("Id", "WorkType", "CatalogueStatus", "CreatedAt", "IsArchived")
            VALUES ($id, 2, 0, $createdAt, 0);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$createdAt", DateTime.UtcNow);

        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
    }

    private static async Task AssertTriggersCreated(SqliteConnection connection)
    {
        var expectedTriggers = new[]
        {
            "TR_MediaWorks_Episode_SeasonRequired_Insert",
            "TR_MediaWorks_Episode_SeasonRequired_Update",
            "TR_MediaWorks_Episode_SeasonSeries_Insert",
            "TR_MediaWorks_Episode_SeasonSeries_Update",
            "TR_Seasons_SeriesOwner_Update",
            "TR_MediaWorks_NoSeriesAssignment_Update",
            "TR_MediaFileAssignments_NoSeries_Insert",
            "TR_MediaFileAssignments_NoSeries_Update"
        };
        var triggers = new Dictionary<string, string>(StringComparer.Ordinal);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name, sql FROM sqlite_master WHERE type = 'trigger';";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            triggers.Add(reader.GetString(0), reader.GetString(1));
        }

        foreach (var trigger in expectedTriggers)
        {
            Assert.Contains(trigger, triggers.Keys);
            Assert.Contains("CREATE TRIGGER", triggers[trigger], StringComparison.OrdinalIgnoreCase);
        }
    }

    private static async Task UpdateSeasonOwner(
        SqliteConnection connection,
        Guid seasonId,
        Guid seriesId)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE "Seasons"
            SET "SeriesWorkId" = $seriesId
            WHERE "Id" = $seasonId;
            """;
        command.Parameters.AddWithValue("$seriesId", seriesId);
        command.Parameters.AddWithValue("$seasonId", seasonId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private static async Task<Guid> ReadSeasonOwner(SqliteConnection connection, Guid seasonId)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"SeriesWorkId\" FROM \"Seasons\" WHERE \"Id\" = $seasonId;";
        command.Parameters.AddWithValue("$seasonId", seasonId);
        return Guid.Parse((string)(await command.ExecuteScalarAsync())!);
    }

    private static async Task AssertAllModelTablesCreated(
        MyVidLibDbContext context,
        SqliteConnection connection)
    {
        var expectedTables = context.Model.GetEntityTypes()
            .Select(entityType => entityType.GetTableName())
            .Where(name => name is not null)
            .Select(name => name!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        var actualTables = new List<string>();

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT name
            FROM sqlite_master
            WHERE type = 'table'
                AND name NOT LIKE 'sqlite_%'
                AND name NOT IN ('__EFMigrationsHistory', '__EFMigrationsLock')
            ORDER BY name;
            """;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            actualTables.Add(reader.GetString(0));
        }

        Assert.Equal(expectedTables, actualTables);
    }

    private static async Task AssertIndexesCreated(SqliteConnection connection)
    {
        var expectedIndexes = new[]
        {
            "UX_MediaFileAssignments_Work_PrimaryActive",
            "UX_MediaFileAssignments_File_PrimaryActive",
            "UQ_MediaFileDuplicates_Primary_Duplicate",
            "UQ_MediaFileDuplicates_DuplicateFile_ConfirmedActive"
        };
        var actualIndexes = new List<string>();

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index';";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            actualIndexes.Add(reader.GetString(0));
        }

        foreach (var index in expectedIndexes)
        {
            Assert.Contains(index, actualIndexes);
        }
    }

    private static async Task AssertEpisodeSeasonBelongsToSeries(
        MyVidLibDbContext context,
        SqliteConnection connection,
        SeedData data)
    {
        var otherSeries = CreateSeries(DateTime.UtcNow);
        var otherSeason = new Season
        {
            Id = Guid.NewGuid(),
            SeriesWorkId = otherSeries.Id,
            Series = otherSeries,
            SeasonKind = SeasonKind.Normal,
            SeasonNumber = 1,
            SortOrder = 1,
            Title = "Other series season",
            CreatedAt = DateTime.UtcNow
        };
        context.AddRange(otherSeries, otherSeason);
        await context.SaveChangesAsync();

        await AssertEpisodeInsertRejected(connection, data.Series.Id, otherSeason.Id);
        await AssertEpisodeInsertRejected(connection, data.Series.Id, Guid.NewGuid());

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE "MediaWorks"
            SET "SeasonId" = $seasonId
            WHERE "Id" = $episodeId;
            """;
        command.Parameters.AddWithValue("$seasonId", otherSeason.Id);
        command.Parameters.AddWithValue("$episodeId", data.Episode.Id);
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());

        command.CommandText =
            """
            UPDATE "MediaWorks"
            SET "SeriesWorkId" = $seriesId
            WHERE "Id" = $episodeId;
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$seriesId", otherSeries.Id);
        command.Parameters.AddWithValue("$episodeId", data.Episode.Id);
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
    }

    private static async Task AssertEpisodeInsertRejected(
        SqliteConnection connection,
        Guid seriesId,
        Guid seasonId)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "MediaWorks"
                ("Id", "WorkType", "SeriesWorkId", "SeasonId", "CatalogueStatus", "CreatedAt", "IsArchived")
            VALUES ($id, 2, $seriesId, $seasonId, 0, $createdAt, 0);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$seriesId", seriesId);
        command.Parameters.AddWithValue("$seasonId", seasonId);
        command.Parameters.AddWithValue("$createdAt", DateTime.UtcNow);

        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
    }

    private static async Task AssertSeriesCannotHaveAssignments(SqliteConnection connection, SeedData data)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "MediaFileAssignments"
                ("Id", "MediaWorkId", "MediaFileId", "Role", "MatchStatus", "AssociatedAt", "IsArchived")
            VALUES ($id, $seriesId, $fileId, 0, 1, $associatedAt, 0);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$seriesId", data.Series.Id);
        command.Parameters.AddWithValue("$fileId", data.FirstFile.Id);
        command.Parameters.AddWithValue("$associatedAt", DateTime.UtcNow);
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());

        command.CommandText =
            """
            INSERT INTO "MediaFileAssignments"
                ("Id", "MediaWorkId", "MediaFileId", "Role", "MatchStatus", "AssociatedAt", "IsArchived")
            VALUES ($id, $movieId, $fileId, 0, 1, $associatedAt, 0);
            """;
        command.Parameters.Clear();
        var assignmentId = Guid.NewGuid();
        command.Parameters.AddWithValue("$id", assignmentId);
        command.Parameters.AddWithValue("$movieId", data.Movie.Id);
        command.Parameters.AddWithValue("$fileId", data.FirstFile.Id);
        command.Parameters.AddWithValue("$associatedAt", DateTime.UtcNow);
        await command.ExecuteNonQueryAsync();

        command.CommandText =
            """
            UPDATE "MediaFileAssignments"
            SET "MediaWorkId" = $seriesId
            WHERE "Id" = $assignmentId;
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$seriesId", data.Series.Id);
        command.Parameters.AddWithValue("$assignmentId", assignmentId);
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());

        command.CommandText =
            """
            UPDATE "MediaWorks"
            SET "WorkType" = 1
            WHERE "Id" = $movieId;
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$movieId", data.Movie.Id);
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());

        command.CommandText = "DELETE FROM \"MediaFileAssignments\" WHERE \"Id\" = $assignmentId;";
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$assignmentId", assignmentId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task AssertActivePrimaryAssignmentIndexes(
        MyVidLibDbContext context,
        SeedData data)
    {
        context.MediaFileAssignments.Add(CreatePrimaryAssignment(data.Movie.Id, data.FirstFile.Id));
        await context.SaveChangesAsync();

        var secondMovie = CreateMovie(DateTime.UtcNow);
        context.Add(secondMovie);
        await context.SaveChangesAsync();

        context.MediaFileAssignments.Add(CreatePrimaryAssignment(secondMovie.Id, data.FirstFile.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        context.MediaFileAssignments.Add(CreatePrimaryAssignment(data.Movie.Id, data.SecondFile.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();
    }

    private static async Task AssertMultipleConfirmedCopies(MyVidLibDbContext context, SeedData data)
    {
        var thirdFile = CreateFile(data.Root.Id, "third.mkv");
        context.Add(thirdFile);
        await context.SaveChangesAsync();

        context.MediaFileDuplicates.AddRange(
            CreateConfirmedDuplicate(data.Movie.Id, data.FirstFile.Id, data.SecondFile.Id),
            CreateConfirmedDuplicate(data.Movie.Id, data.FirstFile.Id, thirdFile.Id));
        await context.SaveChangesAsync();

        context.MediaFileDuplicates.Add(
            CreateConfirmedDuplicate(data.Movie.Id, thirdFile.Id, data.SecondFile.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();
    }

    private static MediaFileDuplicate CreateConfirmedDuplicate(Guid workId, Guid primaryId, Guid copyId) => new()
    {
        Id = Guid.NewGuid(),
        MediaWorkId = workId,
        PrimaryMediaFileId = primaryId,
        DuplicateMediaFileId = copyId,
        MatchStatus = MatchStatus.Confirmed,
        CreatedAt = DateTime.UtcNow
    };

    private static async Task AssertForeignKeysEnabled(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys;";

        Assert.Equal(1L, await command.ExecuteScalarAsync());

        command.CommandText =
            """
            INSERT INTO "MediaFileAssignments"
                ("Id", "MediaWorkId", "MediaFileId", "Role", "MatchStatus", "AssociatedAt", "IsArchived")
            VALUES ($id, $workId, $fileId, 0, 1, $associatedAt, 0);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$workId", Guid.NewGuid());
        command.Parameters.AddWithValue("$fileId", Guid.NewGuid());
        command.Parameters.AddWithValue("$associatedAt", DateTime.UtcNow);

        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
    }

    private sealed record SeedData(
        Movie Movie,
        Series Series,
        Season Season,
        Episode Episode,
        MediaRoot Root,
        MediaFile FirstFile,
        MediaFile SecondFile);
}
