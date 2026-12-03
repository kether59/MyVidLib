using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PreserveScanHistoryAfterRootRemoval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaScans_MediaRoots_MediaRootId",
                table: "MediaScans");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaScans_MediaRoots_MediaRootId",
                table: "MediaScans",
                column: "MediaRootId",
                principalTable: "MediaRoots",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaScans_MediaRoots_MediaRootId",
                table: "MediaScans");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaScans_MediaRoots_MediaRootId",
                table: "MediaScans",
                column: "MediaRootId",
                principalTable: "MediaRoots",
                principalColumn: "Id");
        }
    }
}
