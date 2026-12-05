using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyVidLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M15_TechnicalMediaAnalysis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MediaTechnicalAnalyses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContainerFormat = table.Column<string>(type: "TEXT", nullable: true),
                    ContainerFormatName = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    GlobalBitRate = table.Column<long>(type: "INTEGER", nullable: true),
                    StreamCount = table.Column<int>(type: "INTEGER", nullable: false),
                    FFprobeVersion = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceSizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    SourceLastModifiedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SucceededAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaTechnicalAnalyses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaTechnicalAnalyses_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaTechnicalAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastSucceededAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ErrorCategory = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ErrorCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    ErrorMessageSafe = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaTechnicalAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaTechnicalAttempts_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MediaStreams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MediaTechnicalAnalysisId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StreamIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    StreamType = table.Column<int>(type: "INTEGER", nullable: false),
                    CodecName = table.Column<string>(type: "TEXT", nullable: true),
                    CodecLongName = table.Column<string>(type: "TEXT", nullable: true),
                    Language = table.Column<string>(type: "TEXT", nullable: true),
                    Title = table.Column<string>(type: "TEXT", nullable: true),
                    DispositionJson = table.Column<string>(type: "TEXT", nullable: true),
                    Channels = table.Column<int>(type: "INTEGER", nullable: true),
                    ChannelLayout = table.Column<string>(type: "TEXT", nullable: true),
                    SampleRate = table.Column<int>(type: "INTEGER", nullable: true),
                    BitRate = table.Column<long>(type: "INTEGER", nullable: true),
                    SubtitleKind = table.Column<int>(type: "INTEGER", nullable: true),
                    Width = table.Column<int>(type: "INTEGER", nullable: true),
                    Height = table.Column<int>(type: "INTEGER", nullable: true),
                    AverageFrameRate = table.Column<double>(type: "REAL", nullable: true),
                    PixelFormat = table.Column<string>(type: "TEXT", nullable: true),
                    MediaVideoStream_BitRate = table.Column<long>(type: "INTEGER", nullable: true),
                    Profile = table.Column<string>(type: "TEXT", nullable: true),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: true),
                    ColorRange = table.Column<string>(type: "TEXT", nullable: true),
                    ColorSpace = table.Column<string>(type: "TEXT", nullable: true),
                    ColorTransfer = table.Column<string>(type: "TEXT", nullable: true),
                    ColorPrimaries = table.Column<string>(type: "TEXT", nullable: true),
                    HdrFormat = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaStreams", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaStreams_MediaTechnicalAnalyses_MediaTechnicalAnalysisId",
                        column: x => x.MediaTechnicalAnalysisId,
                        principalTable: "MediaTechnicalAnalyses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_MediaStreams_Analysis_StreamIndex",
                table: "MediaStreams",
                columns: new[] { "MediaTechnicalAnalysisId", "StreamIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MediaTechnicalAnalyses_MediaFileId",
                table: "MediaTechnicalAnalyses",
                column: "MediaFileId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaTechnicalAttempts_Status_NextAttempt",
                table: "MediaTechnicalAttempts",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "UX_MediaTechnicalAttempts_MediaFileId",
                table: "MediaTechnicalAttempts",
                column: "MediaFileId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MediaStreams");

            migrationBuilder.DropTable(
                name: "MediaTechnicalAttempts");

            migrationBuilder.DropTable(
                name: "MediaTechnicalAnalyses");
        }
    }
}
