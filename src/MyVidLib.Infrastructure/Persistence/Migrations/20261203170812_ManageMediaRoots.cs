using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManageMediaRoots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaFiles_MediaRoots_MediaRootId",
                table: "MediaFiles");

            migrationBuilder.DropIndex(
                name: "IX_MediaRoots_AvailabilityStatus",
                table: "MediaRoots");

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "MediaRoots",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql(
                "UPDATE \"MediaRoots\" SET \"Name\" = \"AbsolutePath\" WHERE \"Name\" = '';");

            migrationBuilder.AlterColumn<Guid>(
                name: "MediaRootId",
                table: "MediaFiles",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.CreateIndex(
                name: "IX_MediaRoots_AvailabilityStatus",
                table: "MediaRoots",
                column: "AvailabilityStatus");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFiles_MediaRoots_MediaRootId",
                table: "MediaFiles",
                column: "MediaRootId",
                principalTable: "MediaRoots",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaFiles_MediaRoots_MediaRootId",
                table: "MediaFiles");

            migrationBuilder.DropIndex(
                name: "IX_MediaRoots_AvailabilityStatus",
                table: "MediaRoots");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "MediaRoots");

            migrationBuilder.AlterColumn<Guid>(
                name: "MediaRootId",
                table: "MediaFiles",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaRoots_AvailabilityStatus",
                table: "MediaRoots",
                column: "AvailabilityStatus",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFiles_MediaRoots_MediaRootId",
                table: "MediaFiles",
                column: "MediaRootId",
                principalTable: "MediaRoots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
