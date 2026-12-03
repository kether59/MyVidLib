using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSeasonSeriesOwnerConsistency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_Seasons_SeriesOwner_Update"
                BEFORE UPDATE OF "SeriesWorkId" ON "Seasons"
                WHEN EXISTS (
                    SELECT 1
                    FROM "MediaWorks"
                    WHERE "SeasonId" = OLD."Id"
                        AND "WorkType" = 2
                        AND "SeriesWorkId" IS NOT NEW."SeriesWorkId"
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Season cannot be reassigned while episodes belong to another series');
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER \"TR_Seasons_SeriesOwner_Update\";");
        }
    }
}
