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
            typeof(ProviderSettings)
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
    }

    [Fact]
    public async Task FreshDatabase_MigratesAndEnforcesSqliteConstraints()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync();
        var data = await SeedWorksAndFiles(context);

        context.ChangeTracker.Clear();
        var materialized = await context.MediaWorks.OrderBy(work => work.WorkType).ToListAsync();
        Assert.Collection(
            materialized,
            work => Assert.IsType<Movie>(work),
            work => Assert.IsType<Series>(work),
            work => Assert.IsType<Episode>(work));

        await AssertEpisodeSeasonRequired(connection);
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

        var initialMigration = context.Database.GetMigrations()
            .Single(migration => migration.EndsWith("_InitialCreate", StringComparison.Ordinal));
        await context.GetService<IMigrator>().MigrateAsync(initialMigration);

        var data = await SeedWorksAndFiles(context, includeEpisode: false);
        var savedMovieId = data.Movie.Id;

        await context.Database.MigrateAsync();
        context.ChangeTracker.Clear();
        Assert.NotNull(await context.Set<Movie>().FindAsync(savedMovieId));

        context.MediaFileAssignments.Add(CreatePrimaryAssignment(data.Series.Id, data.FirstFile.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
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
