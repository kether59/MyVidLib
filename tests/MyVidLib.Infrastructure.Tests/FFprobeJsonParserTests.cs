using System.Text.Json;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.Tests;

public class FFprobeJsonParserTests
{
    [Fact]
    public void Parse_ValidJson_ReturnsGeneralAndAllStreamTypes()
    {
        const string json =
            """
            {
              "format": {
                "format_name": "matroska,webm",
                "format_long_name": "Matroska / WebM",
                "duration": "125.500",
                "bit_rate": "2500000"
              },
              "streams": [
                {
                  "index": 0,
                  "codec_type": "video",
                  "codec_name": "h264",
                  "codec_long_name": "H.264",
                  "width": 1920,
                  "height": 1080,
                  "avg_frame_rate": "24000/1001",
                  "pix_fmt": "yuv420p",
                  "profile": "High",
                  "disposition": { "default": 1, "attached_pic": 0 }
                },
                {
                  "index": 1,
                  "codec_type": "video",
                  "codec_name": "mjpeg",
                  "disposition": { "attached_pic": 1 }
                },
                {
                  "index": 2,
                  "codec_type": "audio",
                  "codec_name": "aac",
                  "codec_long_name": "AAC",
                  "channels": 6,
                  "channel_layout": "5.1",
                  "sample_rate": "48000",
                  "bit_rate": "384000",
                  "tags": { "language": "jpn", "title": "Japanese 5.1" }
                },
                {
                  "index": 3,
                  "codec_type": "subtitle",
                  "codec_name": "subrip",
                  "tags": { "language": "eng" }
                }
              ]
            }
            """;

        var result = new FFprobeJsonParser().Parse(json);

        Assert.Equal("matroska,webm", result.ContainerFormat);
        Assert.Equal("Matroska / WebM", result.ContainerFormatName);
        Assert.Equal(125500, result.DurationMs);
        Assert.Equal(2500000, result.GlobalBitRate);
        Assert.Equal(4, result.StreamCount);

        var video = Assert.IsType<FFprobeVideoStreamResult>(result.Streams[0]);
        Assert.True(video.IsPrimary);
        Assert.Equal(1920, video.Width);
        Assert.InRange(video.AverageFrameRate!.Value, 23.97, 23.98);

        var cover = Assert.IsType<FFprobeVideoStreamResult>(result.Streams[1]);
        Assert.False(cover.IsPrimary);

        var audio = Assert.IsType<FFprobeAudioStreamResult>(result.Streams[2]);
        Assert.Equal("jpn", audio.Language);
        Assert.Equal(6, audio.Channels);
        Assert.Equal(48000, audio.SampleRate);

        var subtitle = Assert.IsType<FFprobeSubtitleStreamResult>(result.Streams[3]);
        Assert.Equal("eng", subtitle.Language);
        Assert.Equal(MediaSubtitleKind.Text, subtitle.SubtitleKind);
    }

    [Fact]
    public void Parse_InvalidJson_ThrowsJsonException()
    {
        Assert.ThrowsAny<JsonException>(() =>
            new FFprobeJsonParser().Parse("{ invalid"));
    }

    [Fact]
    public void Parse_MissingAndInvalidValues_RemainsExplicitlyNull()
    {
        const string json =
            """
            {
              "format": { "duration": "not-a-number", "bit_rate": "invalid" },
              "streams": [
                { "index": 0, "codec_type": "video", "avg_frame_rate": "0/0" },
                { "index": 1, "codec_type": "audio", "channels": "unknown" },
                { "index": 2, "codec_type": "subtitle", "codec_name": "hdmv_pgs_subtitle" }
              ]
            }
            """;

        var result = new FFprobeJsonParser().Parse(json);

        Assert.Null(result.DurationMs);
        Assert.Null(result.GlobalBitRate);
        var video = Assert.IsType<FFprobeVideoStreamResult>(result.Streams[0]);
        Assert.Null(video.AverageFrameRate);
        Assert.True(video.IsPrimary);
        var audio = Assert.IsType<FFprobeAudioStreamResult>(result.Streams[1]);
        Assert.Null(audio.Channels);
        var subtitle = Assert.IsType<FFprobeSubtitleStreamResult>(result.Streams[2]);
        Assert.Equal(MediaSubtitleKind.Image, subtitle.SubtitleKind);
    }

    [Fact]
    public void Parse_MultipleStreams_DoesNotGuessAmongVideoCandidates()
    {
        const string json =
            """
            {
              "format": { "format_name": "matroska" },
              "streams": [
                { "index": 0, "codec_type": "video", "codec_name": "h264" },
                { "index": 1, "codec_type": "video", "codec_name": "hevc" },
                { "index": 2, "codec_type": "video", "disposition": { "attached_pic": 1 } },
                { "index": 3, "codec_type": "audio", "codec_name": "aac" },
                { "index": 4, "codec_type": "audio", "codec_name": "opus" },
                { "index": 5, "codec_type": "subtitle", "codec_name": "subrip" },
                { "index": 6, "codec_type": "subtitle", "codec_name": "unknown_subtitle" },
                { "index": 7, "codec_type": "data", "codec_name": "bin_data" }
              ]
            }
            """;

        var result = new FFprobeJsonParser().Parse(json);

        Assert.Equal(8, result.StreamCount);
        Assert.Equal(7, result.Streams.Count);
        Assert.All(result.Streams.OfType<FFprobeVideoStreamResult>(),
            stream => Assert.False(stream.IsPrimary));
        Assert.All(result.Streams.OfType<FFprobeAudioStreamResult>(), stream =>
        {
            Assert.Null(stream.Language);
            Assert.Null(stream.Title);
            Assert.Null(stream.ChannelLayout);
        });
        Assert.Equal(
            MediaSubtitleKind.Text,
            Assert.IsType<FFprobeSubtitleStreamResult>(result.Streams[5]).SubtitleKind);
        Assert.Null(Assert.IsType<FFprobeSubtitleStreamResult>(result.Streams[6]).SubtitleKind);
    }

    [Fact]
    public void Parse_UniqueDefaultVideo_IsPrimaryInsteadOfCover()
    {
        const string json =
            """
            {
              "streams": [
                { "index": 0, "codec_type": "video", "disposition": { "default": 1 } },
                { "index": 1, "codec_type": "video", "disposition": { "attached_pic": 1, "default": 1 } },
                { "index": 2, "codec_type": "video" }
              ]
            }
            """;

        var result = new FFprobeJsonParser().Parse(json);

        Assert.True(Assert.IsType<FFprobeVideoStreamResult>(result.Streams[0]).IsPrimary);
        Assert.False(Assert.IsType<FFprobeVideoStreamResult>(result.Streams[1]).IsPrimary);
        Assert.False(Assert.IsType<FFprobeVideoStreamResult>(result.Streams[2]).IsPrimary);
    }

    [Fact]
    public void Parse_ValidButEmptyObject_ReturnsNoInventedValues()
    {
        var result = new FFprobeJsonParser().Parse("{}");

        Assert.Null(result.ContainerFormat);
        Assert.Null(result.DurationMs);
        Assert.Equal(0, result.StreamCount);
        Assert.Empty(result.Streams);
    }

    [Fact]
    public void Parse_NonObjectRoot_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => new FFprobeJsonParser().Parse("[]"));
    }
}
