using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMediaRootScanSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MediaRootNameSnapshot",
                table: "MediaScans",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MediaRootOriginalId",
                table: "MediaScans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MediaRootPathSnapshot",
                table: "MediaScans",
                type: "TEXT",
                maxLength: 32767,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE MediaScans
                SET MediaRootOriginalId = MediaRootId,
                    MediaRootNameSnapshot = (
                        SELECT Name FROM MediaRoots WHERE MediaRoots.Id = MediaScans.MediaRootId),
                    MediaRootPathSnapshot = (
                        SELECT AbsolutePath FROM MediaRoots WHERE MediaRoots.Id = MediaScans.MediaRootId)
                WHERE MediaRootId IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MediaRootNameSnapshot",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "MediaRootOriginalId",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "MediaRootPathSnapshot",
                table: "MediaScans");
        }
    }
}
