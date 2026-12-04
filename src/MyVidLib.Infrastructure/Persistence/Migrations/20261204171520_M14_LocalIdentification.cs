using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M14_LocalIdentification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Seasons_SeriesWorkId",
                table: "Seasons");

            migrationBuilder.DropIndex(
                name: "IX_MediaWorks_SeasonId",
                table: "MediaWorks");

            migrationBuilder.DropIndex(
                name: "IX_MediaFiles_MediaWorkId",
                table: "MediaFiles");

            migrationBuilder.Sql(
                """
                INSERT INTO "MediaFileAssignments"
                    ("Id", "MediaWorkId", "MediaFileId", "Role", "MatchStatus",
                     "AssociatedAt", "ConfirmedByUserId", "ConfirmedAt", "IsArchived")
                SELECT
                    lower(hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-'
                        || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-'
                        || hex(randomblob(6))),
                    file."MediaWorkId",
                    file."Id",
                    0,
                    3,
                    CURRENT_TIMESTAMP,
                    NULL,
                    NULL,
                    0
                FROM "MediaFiles" AS file
                WHERE file."MediaWorkId" IS NOT NULL
                    AND NOT EXISTS (
                        SELECT 1
                        FROM "MediaFileAssignments" AS assignment
                        WHERE assignment."MediaFileId" = file."Id"
                            AND assignment."Role" = 0
                            AND assignment."IsArchived" = 0);

                CREATE TEMP TABLE "__M14LegacyAssignmentCheck" (
                    "Valid" INTEGER NOT NULL CHECK ("Valid" = 1));
                INSERT INTO "__M14LegacyAssignmentCheck" ("Valid")
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1
                    FROM "MediaFiles" AS file
                    WHERE file."MediaWorkId" IS NOT NULL
                        AND NOT EXISTS (
                            SELECT 1
                            FROM "MediaFileAssignments" AS assignment
                            WHERE assignment."MediaFileId" = file."Id"
                                AND assignment."MediaWorkId" = file."MediaWorkId"
                                AND assignment."Role" = 0
                                AND assignment."IsArchived" = 0))
                    THEN 1 ELSE 0 END;
                DROP TABLE "__M14LegacyAssignmentCheck";
                """);

            migrationBuilder.DropColumn(
                name: "MediaWorkId",
                table: "MediaFiles");

            migrationBuilder.AddColumn<int>(
                name: "EpisodeType",
                table: "MediaWorks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "MediaWorks"
                SET "EpisodeType" = 0
                WHERE "WorkType" = 2 AND "EpisodeType" IS NULL;
                """);

            migrationBuilder.AddColumn<int>(
                name: "InternalEpisodeNumber",
                table: "MediaWorks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReleaseYear",
                table: "MediaWorks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MediaIdentificationProposals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SuggestedTitle = table.Column<string>(type: "TEXT", nullable: true),
                    SuggestedReleaseYear = table.Column<int>(type: "INTEGER", nullable: true),
                    SuggestedWorkType = table.Column<int>(type: "INTEGER", nullable: true),
                    SuggestedSeriesTitle = table.Column<string>(type: "TEXT", nullable: true),
                    SuggestedSeasonNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    SuggestedSeasonKind = table.Column<int>(type: "INTEGER", nullable: true),
                    SuggestedEpisodeNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    SuggestedEpisodeType = table.Column<int>(type: "INTEGER", nullable: true),
                    EvidenceJson = table.Column<string>(type: "TEXT", nullable: false),
                    AmbiguousFieldsJson = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ParserVersion = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    IsManuallyEdited = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastAnalyzedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ResolvedMediaWorkId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaIdentificationProposals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaIdentificationProposals_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MediaIdentificationProposals_MediaWorks_ResolvedMediaWorkId",
                        column: x => x.ResolvedMediaWorkId,
                        principalTable: "MediaWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_Seasons_Series_Number",
                table: "Seasons",
                columns: new[] { "SeriesWorkId", "SeasonNumber" },
                unique: true,
                filter: "\"SeasonNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Seasons_Series_TechnicalKind",
                table: "Seasons",
                columns: new[] { "SeriesWorkId", "SeasonKind" },
                unique: true,
                filter: "\"SeasonKind\" IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "UX_MediaWorks_Season_EpisodeNumber",
                table: "MediaWorks",
                columns: new[] { "SeasonId", "InternalEpisodeNumber" },
                unique: true,
                filter: "\"WorkType\" = 2 AND \"InternalEpisodeNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MediaIdentificationProposals_ResolvedMediaWorkId",
                table: "MediaIdentificationProposals",
                column: "ResolvedMediaWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaIdentificationProposals_Status_AnalyzedAt",
                table: "MediaIdentificationProposals",
                columns: new[] { "Status", "LastAnalyzedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_MediaIdentificationProposals_MediaFile",
                table: "MediaIdentificationProposals",
                column: "MediaFileId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MediaIdentificationProposals");

            migrationBuilder.DropIndex(
                name: "UX_Seasons_Series_Number",
                table: "Seasons");

            migrationBuilder.DropIndex(
                name: "UX_Seasons_Series_TechnicalKind",
                table: "Seasons");

            migrationBuilder.DropIndex(
                name: "UX_MediaWorks_Season_EpisodeNumber",
                table: "MediaWorks");

            migrationBuilder.DropColumn(
                name: "EpisodeType",
                table: "MediaWorks");

            migrationBuilder.DropColumn(
                name: "InternalEpisodeNumber",
                table: "MediaWorks");

            migrationBuilder.DropColumn(
                name: "ReleaseYear",
                table: "MediaWorks");

            migrationBuilder.AddColumn<Guid>(
                name: "MediaWorkId",
                table: "MediaFiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "MediaFiles"
                SET "MediaWorkId" = (
                    SELECT assignment."MediaWorkId"
                    FROM "MediaFileAssignments" AS assignment
                    WHERE assignment."MediaFileId" = "MediaFiles"."Id"
                        AND assignment."Role" = 0
                        AND assignment."IsArchived" = 0
                    LIMIT 1);
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Seasons_SeriesWorkId",
                table: "Seasons",
                column: "SeriesWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaWorks_SeasonId",
                table: "MediaWorks",
                column: "SeasonId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_MediaWorkId",
                table: "MediaFiles",
                column: "MediaWorkId");

        }
    }
}
