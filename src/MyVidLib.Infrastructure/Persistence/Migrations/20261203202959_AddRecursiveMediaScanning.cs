using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecursiveMediaScanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MediaScanScopes_MediaScanId",
                table: "MediaScanScopes");

            migrationBuilder.DropIndex(
                name: "IX_MediaScans_MediaRootId",
                table: "MediaScans");

            migrationBuilder.AddColumn<int>(
                name: "ErrorCount",
                table: "MediaScans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FilesAddedCount",
                table: "MediaScans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FilesChangedCount",
                table: "MediaScans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FilesDiscoveredCount",
                table: "MediaScans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FilesMarkedMissingCount",
                table: "MediaScans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ConsecutiveMissingScans",
                table: "MediaFiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstMissingAt",
                table: "MediaFiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SourceLastModifiedAt",
                table: "MediaFiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_MediaScanScopes_Scan_RelativePath",
                table: "MediaScanScopes",
                columns: new[] { "MediaScanId", "RelativeDirectoryPath" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaScans_MediaRootId_StartedAt",
                table: "MediaScans",
                columns: new[] { "MediaRootId", "StartedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_MediaScanScopes_Scan_RelativePath",
                table: "MediaScanScopes");

            migrationBuilder.DropIndex(
                name: "IX_MediaScans_MediaRootId_StartedAt",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "ErrorCount",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "FilesAddedCount",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "FilesChangedCount",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "FilesDiscoveredCount",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "FilesMarkedMissingCount",
                table: "MediaScans");

            migrationBuilder.DropColumn(
                name: "ConsecutiveMissingScans",
                table: "MediaFiles");

            migrationBuilder.DropColumn(
                name: "FirstMissingAt",
                table: "MediaFiles");

            migrationBuilder.DropColumn(
                name: "SourceLastModifiedAt",
                table: "MediaFiles");

            migrationBuilder.CreateIndex(
                name: "IX_MediaScanScopes_MediaScanId",
                table: "MediaScanScopes",
                column: "MediaScanId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaScans_MediaRootId",
                table: "MediaScans",
                column: "MediaRootId");
        }
    }
}
