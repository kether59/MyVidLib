using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenMediaRootPaths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NormalizedAbsolutePath",
                table: "MediaRoots",
                type: "TEXT",
                maxLength: 32767,
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql(
                """
                UPDATE "MediaRoots"
                SET "NormalizedAbsolutePath" =
                    CASE
                        WHEN "PathCaseMode" = 0 THEN UPPER("AbsolutePath")
                        ELSE "AbsolutePath"
                    END;
                """);

            migrationBuilder.CreateIndex(
                name: "UQ_MediaRoots_NormalizedAbsolutePath",
                table: "MediaRoots",
                column: "NormalizedAbsolutePath",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_MediaRoots_NormalizedAbsolutePath",
                table: "MediaRoots");

            migrationBuilder.DropColumn(
                name: "NormalizedAbsolutePath",
                table: "MediaRoots");
        }
    }
}
