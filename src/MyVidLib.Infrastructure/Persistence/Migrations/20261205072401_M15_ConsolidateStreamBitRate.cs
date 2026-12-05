using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M15_ConsolidateStreamBitRate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "MediaStreams"
                SET "BitRate" = "MediaVideoStream_BitRate"
                WHERE "StreamType" = 0
                    AND "MediaVideoStream_BitRate" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "MediaVideoStream_BitRate",
                table: "MediaStreams");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "MediaVideoStream_BitRate",
                table: "MediaStreams",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "MediaStreams"
                SET "MediaVideoStream_BitRate" = "BitRate"
                WHERE "StreamType" = 0
                    AND "BitRate" IS NOT NULL;
                """);
        }
    }
}
