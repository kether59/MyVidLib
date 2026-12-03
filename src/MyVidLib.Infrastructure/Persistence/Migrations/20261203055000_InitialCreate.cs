using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "TEXT", nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationSettings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "Classifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Label = table.Column<string>(type: "TEXT", nullable: false),
                    ParentClassificationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    IsDeprecated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Classifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Classifications_Classifications_ParentClassificationId",
                        column: x => x.ParentClassificationId,
                        principalTable: "Classifications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MediaRoots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AbsolutePath = table.Column<string>(type: "TEXT", nullable: false),
                    AvailabilityStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    PathCaseMode = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaRoots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Providers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Priority = table.Column<int>(type: "INTEGER", nullable: false),
                    DailyQuota = table.Column<int>(type: "INTEGER", nullable: true),
                    RequestTimeoutSeconds = table.Column<int>(type: "INTEGER", nullable: true),
                    LastAccessedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Providers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NormalizedUserName = table.Column<string>(type: "TEXT", nullable: false),
                    Role = table.Column<int>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MediaFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaRootId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RelativePath = table.Column<string>(type: "TEXT", nullable: false),
                    NormalizedRelativePath = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Extension = table.Column<string>(type: "TEXT", nullable: false),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    AvailabilityStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastVerifiedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DurationMs = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaFiles_MediaRoots_MediaRootId",
                        column: x => x.MediaRootId,
                        principalTable: "MediaRoots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaScans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ScanType = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ScannedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MediaRootId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CorrelationId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaScans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaScans_MediaRoots_MediaRootId",
                        column: x => x.MediaRootId,
                        principalTable: "MediaRoots",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "EpisodeExternalReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExternalKind = table.Column<int>(type: "INTEGER", nullable: false),
                    ProviderValue = table.Column<string>(type: "TEXT", nullable: false),
                    ProviderSeasonNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    ProviderEpisodeNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EpisodeExternalReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EpisodeExternalReferences_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProviderSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProviderSettings_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSettings_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaFingerprints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Algorithm = table.Column<int>(type: "INTEGER", nullable: false),
                    FingerprintKind = table.Column<int>(type: "INTEGER", nullable: false),
                    HashValue = table.Column<string>(type: "TEXT", nullable: false),
                    CalculatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CalculationStatus = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaFingerprints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaFingerprints_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaScanErrors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaScanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Severity = table.Column<int>(type: "INTEGER", nullable: false),
                    ErrorCode = table.Column<string>(type: "TEXT", nullable: false),
                    SafeMessage = table.Column<string>(type: "TEXT", nullable: false),
                    Phase = table.Column<string>(type: "TEXT", nullable: false),
                    RelativePath = table.Column<string>(type: "TEXT", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaScanErrors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaScanErrors_MediaScans_MediaScanId",
                        column: x => x.MediaScanId,
                        principalTable: "MediaScans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaScanScopes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaScanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RelativeDirectoryPath = table.Column<string>(type: "TEXT", nullable: false),
                    EnumerationStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaScanScopes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaScanScopes_MediaScans_MediaScanId",
                        column: x => x.MediaScanId,
                        principalTable: "MediaScans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EpisodeExternalMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EpisodeExternalReferenceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EpisodeWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Confidence = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ValidatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ValidatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EpisodeExternalMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EpisodeExternalMappings_EpisodeExternalReferences_EpisodeExternalReferenceId",
                        column: x => x.EpisodeExternalReferenceId,
                        principalTable: "EpisodeExternalReferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EpisodeStoryArcs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoryArcId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EpisodeWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EpisodeId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EpisodeStoryArcs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MediaFileAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Role = table.Column<int>(type: "INTEGER", nullable: false),
                    MatchStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    AssociatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ConfirmedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaFileAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaFileAssignments_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MediaFileDuplicates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PrimaryMediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DuplicateMediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MatchStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    DetectionMethod = table.Column<int>(type: "INTEGER", nullable: false),
                    Confidence = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ConfirmedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaFileDuplicates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaFileDuplicates_MediaFiles_DuplicateMediaFileId",
                        column: x => x.DuplicateMediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MediaFileDuplicates_MediaFiles_PrimaryMediaFileId",
                        column: x => x.PrimaryMediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MediaWorkClassifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClassificationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaWorkClassifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaWorkClassifications_Classifications_ClassificationId",
                        column: x => x.ClassificationId,
                        principalTable: "Classifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaWorkExternalIds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExternalKind = table.Column<int>(type: "INTEGER", nullable: false),
                    ProviderValue = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Confidence = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ValidatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ValidatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaWorkExternalIds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaWorkExternalIds_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaWorkMetadata",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FieldName = table.Column<string>(type: "TEXT", nullable: false),
                    LocaleCode = table.Column<string>(type: "TEXT", nullable: false),
                    ValueType = table.Column<int>(type: "INTEGER", nullable: false),
                    RawValue = table.Column<string>(type: "TEXT", nullable: true),
                    CandidateValue = table.Column<string>(type: "TEXT", nullable: false),
                    Provenance = table.Column<int>(type: "INTEGER", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Validation = table.Column<int>(type: "INTEGER", nullable: false),
                    IsSelected = table.Column<bool>(type: "INTEGER", nullable: false),
                    SelectedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    FetchedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastFetchedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaWorkMetadata", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaWorkMetadata_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MediaWorkRelations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TargetWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RelationType = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaWorkRelations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MediaWorks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkType = table.Column<int>(type: "INTEGER", nullable: false),
                    SeriesWorkId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Title = table.Column<string>(type: "TEXT", nullable: true),
                    OriginalTitle = table.Column<string>(type: "TEXT", nullable: true),
                    SortTitle = table.Column<string>(type: "TEXT", nullable: true),
                    CatalogueStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SeasonId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaWorks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaWorks_MediaWorks_SeriesWorkId",
                        column: x => x.SeriesWorkId,
                        principalTable: "MediaWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Seasons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SeriesWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SeasonKind = table.Column<int>(type: "INTEGER", nullable: false),
                    SeasonNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Seasons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Seasons_MediaWorks_SeriesWorkId",
                        column: x => x.SeriesWorkId,
                        principalTable: "MediaWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StoryArcs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SeriesWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SeriesId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoryArcs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StoryArcs_MediaWorks_SeriesId",
                        column: x => x.SeriesId,
                        principalTable: "MediaWorks",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WatchProgresses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PositionMs = table.Column<long>(type: "INTEGER", nullable: true),
                    DurationMs = table.Column<long>(type: "INTEGER", nullable: true),
                    MediaEndReached = table.Column<bool>(type: "INTEGER", nullable: true),
                    Watched = table.Column<int>(type: "INTEGER", nullable: false),
                    LastMediaFileId = table.Column<Guid>(type: "TEXT", nullable: true),
                    LastMediaFileAssignmentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastWatchedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Source = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchProgresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchProgresses_MediaWorks_MediaWorkId",
                        column: x => x.MediaWorkId,
                        principalTable: "MediaWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WatchProgresses_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WatchSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaWorkId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    PositionMs = table.Column<long>(type: "INTEGER", nullable: true),
                    DurationMs = table.Column<long>(type: "INTEGER", nullable: true),
                    MediaEndReached = table.Column<bool>(type: "INTEGER", nullable: true),
                    Source = table.Column<int>(type: "INTEGER", nullable: false),
                    LastCheckpointAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MediaFileId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MediaFileAssignmentId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchSessions_MediaFileAssignments_MediaFileAssignmentId",
                        column: x => x.MediaFileAssignmentId,
                        principalTable: "MediaFileAssignments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WatchSessions_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WatchSessions_MediaWorks_MediaWorkId",
                        column: x => x.MediaWorkId,
                        principalTable: "MediaWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WatchSessions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SeasonExternalIds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SeasonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExternalKind = table.Column<int>(type: "INTEGER", nullable: false),
                    ProviderValue = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Confidence = table.Column<int>(type: "INTEGER", nullable: true),
                    ProviderSeasonNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ValidatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ValidatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeasonExternalIds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SeasonExternalIds_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SeasonExternalIds_Seasons_SeasonId",
                        column: x => x.SeasonId,
                        principalTable: "Seasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SeasonMetadata",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SeasonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FieldName = table.Column<string>(type: "TEXT", nullable: false),
                    LocaleCode = table.Column<string>(type: "TEXT", nullable: false),
                    ValueType = table.Column<int>(type: "INTEGER", nullable: false),
                    RawValue = table.Column<string>(type: "TEXT", nullable: true),
                    CandidateValue = table.Column<string>(type: "TEXT", nullable: false),
                    Provenance = table.Column<int>(type: "INTEGER", nullable: false),
                    ProviderId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Validation = table.Column<int>(type: "INTEGER", nullable: false),
                    IsSelected = table.Column<bool>(type: "INTEGER", nullable: false),
                    SelectedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    FetchedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastFetchedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeasonMetadata", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SeasonMetadata_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SeasonMetadata_Seasons_SeasonId",
                        column: x => x.SeasonId,
                        principalTable: "Seasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Classifications_ParentClassificationId",
                table: "Classifications",
                column: "ParentClassificationId");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodeExternalMappings_EpisodeExternalReferenceId",
                table: "EpisodeExternalMappings",
                column: "EpisodeExternalReferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodeExternalMappings_EpisodeWorkId",
                table: "EpisodeExternalMappings",
                column: "EpisodeWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodeExternalReferences_ProviderId",
                table: "EpisodeExternalReferences",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodeStoryArcs_EpisodeId",
                table: "EpisodeStoryArcs",
                column: "EpisodeId");

            migrationBuilder.CreateIndex(
                name: "IX_EpisodeStoryArcs_StoryArcId",
                table: "EpisodeStoryArcs",
                column: "StoryArcId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFileAssignments_Work_File",
                table: "MediaFileAssignments",
                columns: new[] { "MediaWorkId", "MediaFileId" });

            migrationBuilder.CreateIndex(
                name: "UX_MediaFileAssignments_File_PrimaryActive",
                table: "MediaFileAssignments",
                columns: new[] { "MediaFileId", "Role", "IsArchived" },
                unique: true,
                filter: "\"Role\" = 0 AND \"IsArchived\" = 0");

            migrationBuilder.CreateIndex(
                name: "UX_MediaFileAssignments_Work_PrimaryActive",
                table: "MediaFileAssignments",
                columns: new[] { "MediaWorkId", "Role", "IsArchived" },
                unique: true,
                filter: "\"Role\" = 0 AND \"IsArchived\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFileDuplicates_Work_Status_Archived",
                table: "MediaFileDuplicates",
                columns: new[] { "MediaWorkId", "MatchStatus", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "UQ_MediaFileDuplicates_DuplicateFile_ConfirmedActive",
                table: "MediaFileDuplicates",
                column: "DuplicateMediaFileId",
                unique: true,
                filter: "\"MatchStatus\" = 1 AND \"IsArchived\" = 0");

            migrationBuilder.CreateIndex(
                name: "UQ_MediaFileDuplicates_Primary_Duplicate",
                table: "MediaFileDuplicates",
                columns: new[] { "PrimaryMediaFileId", "DuplicateMediaFileId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_AvailabilityStatus",
                table: "MediaFiles",
                column: "AvailabilityStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_LastVerifiedAt",
                table: "MediaFiles",
                columns: new[] { "MediaRootId", "LastVerifiedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_MediaRootId",
                table: "MediaFiles",
                column: "MediaRootId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_MediaWorkId",
                table: "MediaFiles",
                column: "MediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_SizeBytes",
                table: "MediaFiles",
                column: "SizeBytes");

            migrationBuilder.CreateIndex(
                name: "UQ_MediaFiles_Root_RelativePath",
                table: "MediaFiles",
                columns: new[] { "MediaRootId", "NormalizedRelativePath" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaFingerprints_MediaFileId",
                table: "MediaFingerprints",
                column: "MediaFileId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaRoots_AvailabilityStatus",
                table: "MediaRoots",
                column: "AvailabilityStatus",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_MediaRoots_AbsolutePath",
                table: "MediaRoots",
                column: "AbsolutePath",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaScanErrors_MediaScanId",
                table: "MediaScanErrors",
                column: "MediaScanId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaScans_MediaRootId",
                table: "MediaScans",
                column: "MediaRootId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaScanScopes_MediaScanId",
                table: "MediaScanScopes",
                column: "MediaScanId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkClassifications_ClassificationId",
                table: "MediaWorkClassifications",
                column: "ClassificationId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkClassifications_MediaWorkId",
                table: "MediaWorkClassifications",
                column: "MediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkExternalIds_MediaWorkId",
                table: "MediaWorkExternalIds",
                column: "MediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkExternalIds_ProviderId",
                table: "MediaWorkExternalIds",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkMetadata_MediaWorkId",
                table: "MediaWorkMetadata",
                column: "MediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkMetadata_ProviderId",
                table: "MediaWorkMetadata",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkRelations_SourceWorkId",
                table: "MediaWorkRelations",
                column: "SourceWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorkRelations_TargetWorkId",
                table: "MediaWorkRelations",
                column: "TargetWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorks_SeasonId",
                table: "MediaWorks",
                column: "SeasonId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorks_SeriesWorkId",
                table: "MediaWorks",
                column: "SeriesWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorks_WorkType",
                table: "MediaWorks",
                column: "WorkType");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderSettings_ProviderId",
                table: "ProviderSettings",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_SeasonExternalIds_ProviderId",
                table: "SeasonExternalIds",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_SeasonExternalIds_SeasonId",
                table: "SeasonExternalIds",
                column: "SeasonId");

            migrationBuilder.CreateIndex(
                name: "IX_SeasonMetadata_ProviderId",
                table: "SeasonMetadata",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_SeasonMetadata_SeasonId",
                table: "SeasonMetadata",
                column: "SeasonId");

            migrationBuilder.CreateIndex(
                name: "IX_Seasons_SeriesWorkId",
                table: "Seasons",
                column: "SeriesWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_StoryArcs_SeriesId",
                table: "StoryArcs",
                column: "SeriesId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSettings_UserId",
                table: "UserSettings",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchProgresses_MediaWorkId",
                table: "WatchProgresses",
                column: "MediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchProgresses_UserId",
                table: "WatchProgresses",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchSessions_MediaFileAssignmentId",
                table: "WatchSessions",
                column: "MediaFileAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchSessions_MediaFileId",
                table: "WatchSessions",
                column: "MediaFileId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchSessions_MediaWorkId",
                table: "WatchSessions",
                column: "MediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchSessions_UserId",
                table: "WatchSessions",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_EpisodeExternalMappings_MediaWorks_EpisodeWorkId",
                table: "EpisodeExternalMappings",
                column: "EpisodeWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EpisodeStoryArcs_MediaWorks_EpisodeId",
                table: "EpisodeStoryArcs",
                column: "EpisodeId",
                principalTable: "MediaWorks",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_EpisodeStoryArcs_StoryArcs_StoryArcId",
                table: "EpisodeStoryArcs",
                column: "StoryArcId",
                principalTable: "StoryArcs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFileAssignments_MediaWorks_MediaWorkId",
                table: "MediaFileAssignments",
                column: "MediaWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFileDuplicates_MediaWorks_MediaWorkId",
                table: "MediaFileDuplicates",
                column: "MediaWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaWorkClassifications_MediaWorks_MediaWorkId",
                table: "MediaWorkClassifications",
                column: "MediaWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaWorkExternalIds_MediaWorks_MediaWorkId",
                table: "MediaWorkExternalIds",
                column: "MediaWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaWorkMetadata_MediaWorks_MediaWorkId",
                table: "MediaWorkMetadata",
                column: "MediaWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaWorkRelations_MediaWorks_SourceWorkId",
                table: "MediaWorkRelations",
                column: "SourceWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaWorkRelations_MediaWorks_TargetWorkId",
                table: "MediaWorkRelations",
                column: "TargetWorkId",
                principalTable: "MediaWorks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaWorks_Seasons_SeasonId",
                table: "MediaWorks",
                column: "SeasonId",
                principalTable: "Seasons",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Seasons_MediaWorks_SeriesWorkId",
                table: "Seasons");

            migrationBuilder.DropTable(
                name: "ApplicationSettings");

            migrationBuilder.DropTable(
                name: "EpisodeExternalMappings");

            migrationBuilder.DropTable(
                name: "EpisodeStoryArcs");

            migrationBuilder.DropTable(
                name: "MediaFileDuplicates");

            migrationBuilder.DropTable(
                name: "MediaFingerprints");

            migrationBuilder.DropTable(
                name: "MediaScanErrors");

            migrationBuilder.DropTable(
                name: "MediaScanScopes");

            migrationBuilder.DropTable(
                name: "MediaWorkClassifications");

            migrationBuilder.DropTable(
                name: "MediaWorkExternalIds");

            migrationBuilder.DropTable(
                name: "MediaWorkMetadata");

            migrationBuilder.DropTable(
                name: "MediaWorkRelations");

            migrationBuilder.DropTable(
                name: "ProviderSettings");

            migrationBuilder.DropTable(
                name: "SeasonExternalIds");

            migrationBuilder.DropTable(
                name: "SeasonMetadata");

            migrationBuilder.DropTable(
                name: "UserSettings");

            migrationBuilder.DropTable(
                name: "WatchProgresses");

            migrationBuilder.DropTable(
                name: "WatchSessions");

            migrationBuilder.DropTable(
                name: "EpisodeExternalReferences");

            migrationBuilder.DropTable(
                name: "StoryArcs");

            migrationBuilder.DropTable(
                name: "MediaScans");

            migrationBuilder.DropTable(
                name: "Classifications");

            migrationBuilder.DropTable(
                name: "MediaFileAssignments");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Providers");

            migrationBuilder.DropTable(
                name: "MediaFiles");

            migrationBuilder.DropTable(
                name: "MediaRoots");

            migrationBuilder.DropTable(
                name: "MediaWorks");

            migrationBuilder.DropTable(
                name: "Seasons");
        }
    }
}
