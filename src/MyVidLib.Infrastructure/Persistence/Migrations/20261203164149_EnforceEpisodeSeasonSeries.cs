using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceEpisodeSeasonSeries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaWorks_Episode_SeasonSeries_Insert"
                BEFORE INSERT ON "MediaWorks"
                WHEN NEW."WorkType" = 2
                    AND NEW."SeasonId" IS NOT NULL
                    AND NOT EXISTS (
                        SELECT 1
                        FROM "Seasons"
                        WHERE "Id" = NEW."SeasonId"
                            AND "SeriesWorkId" = NEW."SeriesWorkId"
                    )
                BEGIN
                    SELECT RAISE(ABORT, 'Episode season must belong to its series');
                END;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaWorks_Episode_SeasonSeries_Update"
                BEFORE UPDATE OF "WorkType", "SeasonId", "SeriesWorkId" ON "MediaWorks"
                WHEN NEW."WorkType" = 2
                    AND NEW."SeasonId" IS NOT NULL
                    AND NOT EXISTS (
                        SELECT 1
                        FROM "Seasons"
                        WHERE "Id" = NEW."SeasonId"
                            AND "SeriesWorkId" = NEW."SeriesWorkId"
                    )
                BEGIN
                    SELECT RAISE(ABORT, 'Episode season must belong to its series');
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaWorks_Episode_SeasonSeries_Update\";");
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaWorks_Episode_SeasonSeries_Insert\";");
        }
    }
}
