using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceWorkAssignmentRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaWorks_Episode_SeasonRequired_Insert"
                BEFORE INSERT ON "MediaWorks"
                WHEN NEW."WorkType" = 2 AND NEW."SeasonId" IS NULL
                BEGIN
                    SELECT RAISE(ABORT, 'Episode requires SeasonId');
                END;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaWorks_Episode_SeasonRequired_Update"
                BEFORE UPDATE OF "WorkType", "SeasonId" ON "MediaWorks"
                WHEN NEW."WorkType" = 2 AND NEW."SeasonId" IS NULL
                BEGIN
                    SELECT RAISE(ABORT, 'Episode requires SeasonId');
                END;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaFileAssignments_NoSeries_Insert"
                BEFORE INSERT ON "MediaFileAssignments"
                WHEN EXISTS (
                    SELECT 1
                    FROM "MediaWorks"
                    WHERE "Id" = NEW."MediaWorkId" AND "WorkType" = 1
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Series cannot have a direct video assignment');
                END;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaFileAssignments_NoSeries_Update"
                BEFORE UPDATE OF "MediaWorkId" ON "MediaFileAssignments"
                WHEN EXISTS (
                    SELECT 1
                    FROM "MediaWorks"
                    WHERE "Id" = NEW."MediaWorkId" AND "WorkType" = 1
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Series cannot have a direct video assignment');
                END;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER "TR_MediaWorks_NoSeriesAssignment_Update"
                BEFORE UPDATE OF "WorkType" ON "MediaWorks"
                WHEN NEW."WorkType" = 1
                    AND EXISTS (
                        SELECT 1
                        FROM "MediaFileAssignments"
                        WHERE "MediaWorkId" = NEW."Id"
                    )
                BEGIN
                    SELECT RAISE(ABORT, 'Series cannot have a direct video assignment');
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaWorks_NoSeriesAssignment_Update\";");
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaFileAssignments_NoSeries_Update\";");
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaFileAssignments_NoSeries_Insert\";");
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaWorks_Episode_SeasonRequired_Update\";");
            migrationBuilder.Sql("DROP TRIGGER \"TR_MediaWorks_Episode_SeasonRequired_Insert\";");
        }
    }
}
