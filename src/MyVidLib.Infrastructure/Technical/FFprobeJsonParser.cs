using System.Globalization;
using System.Text.Json;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobeJsonParser
{
    public FFprobeResult Parse(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The FFprobe document root must be an object.");
        }

        string? containerFormat = null;
        string? containerFormatName = null;
        long? globalBitRate = null;
        long? durationMs = null;
        var streamCount = 0;
        var videoStreams = new List<(FFprobeVideoStreamResult Stream, bool IsDefault)>();

        if (root.TryGetProperty("format", out var format) &&
            format.ValueKind == JsonValueKind.Object)
        {
            containerFormat = GetNullableString(format, "format_name");
            containerFormatName = GetNullableString(format, "format_long_name");
            globalBitRate = GetNullableInt64(format, "bit_rate");
            durationMs = GetDurationMilliseconds(format);
        }

        var streams = new List<FFprobeStreamResult>();
        if (root.TryGetProperty("streams", out var streamElements) &&
            streamElements.ValueKind == JsonValueKind.Array)
        {
            streamCount = streamElements.GetArrayLength();
            var elementIndex = 0;
            foreach (var stream in streamElements.EnumerateArray())
            {
                var fallbackIndex = elementIndex++;
                if (stream.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var index = GetNullableInt32(stream, "index") ?? fallbackIndex;
                var streamType = GetNullableString(stream, "codec_type");
                var codecName = GetNullableString(stream, "codec_name");
                var codecLongName = GetNullableString(stream, "codec_long_name");
                var language = GetTag(stream, "language");
                var title = GetTag(stream, "title");
                var dispositionJson = SerializeDisposition(stream);

                if (string.Equals(streamType, "video", StringComparison.OrdinalIgnoreCase))
                {
                    var isCover = IsCoverDisposition(stream);
                    var videoStream = new FFprobeVideoStreamResult(
                        index,
                        codecName,
                        codecLongName,
                        language,
                        title,
                        dispositionJson,
                        GetNullableInt32(stream, "width"),
                        GetNullableInt32(stream, "height"),
                        GetFrameRate(stream),
                        GetNullableString(stream, "pix_fmt"),
                        GetNullableInt64(stream, "bit_rate"),
                        GetNullableString(stream, "profile"),
                        false,
                        GetNullableString(stream, "color_range"),
                        GetNullableString(stream, "color_space"),
                        GetNullableString(stream, "color_transfer"),
                        GetNullableString(stream, "color_primaries"),
                        GetHdrFormat(stream));
                    streams.Add(videoStream);
                    if (!isCover)
                    {
                        videoStreams.Add((videoStream, IsDefaultDisposition(stream)));
                    }
                }
                else if (string.Equals(streamType, "audio", StringComparison.OrdinalIgnoreCase))
                {
                    streams.Add(new FFprobeAudioStreamResult(
                        index,
                        codecName,
                        codecLongName,
                        language,
                        title,
                        dispositionJson,
                        GetNullableInt32(stream, "channels"),
                        GetNullableString(stream, "channel_layout"),
                        GetNullableInt32(stream, "sample_rate"),
                        GetNullableInt64(stream, "bit_rate")));
                }
                else if (string.Equals(streamType, "subtitle", StringComparison.OrdinalIgnoreCase))
                {
                    streams.Add(new FFprobeSubtitleStreamResult(
                        index,
                        codecName,
                        codecLongName,
                        language,
                        title,
                        dispositionJson,
                        GetSubtitleKind(codecName)));
                }
            }
        }

        var defaultVideoStreams = videoStreams.Where(entry => entry.IsDefault).ToArray();
        var primary = defaultVideoStreams.Length == 1
            ? defaultVideoStreams[0].Stream
            : defaultVideoStreams.Length == 0 && videoStreams.Count == 1
                ? videoStreams[0].Stream
                : null;
        if (primary is not null)
        {
            streams = streams.Select(stream =>
                stream is FFprobeVideoStreamResult video
                    ? video with { IsPrimary = ReferenceEquals(video, primary) }
                    : stream).ToList();
        }

        return new FFprobeResult(
            containerFormat,
            containerFormatName,
            globalBitRate,
            streamCount,
            durationMs,
            streams);
    }

    private static MediaSubtitleKind? GetSubtitleKind(string? codecName)
    {
        if (string.IsNullOrWhiteSpace(codecName))
        {
            return null;
        }

        var imageCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "dvd_subtitle", "dvb_subtitle", "hdmv_pgs_subtitle", "xsub"
        };
        if (imageCodecs.Contains(codecName))
        {
            return MediaSubtitleKind.Image;
        }

        var textCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ass", "dvb_teletext", "microdvd", "mov_text", "realtext", "sami",
            "srt", "ssa", "subrip", "text", "ttml", "webvtt"
        };
        return textCodecs.Contains(codecName) ? MediaSubtitleKind.Text : null;
    }

    private static bool IsCoverDisposition(JsonElement stream)
    {
        if (!stream.TryGetProperty("disposition", out var disposition) ||
            disposition.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return TryGetBool(disposition, "attached_pic") || TryGetBool(disposition, "timed_thumbnails");
    }

    private static bool IsDefaultDisposition(JsonElement stream) =>
        stream.TryGetProperty("disposition", out var disposition) &&
        disposition.ValueKind == JsonValueKind.Object &&
        TryGetBool(disposition, "default");

    private static string? SerializeDisposition(JsonElement stream)
    {
        if (!stream.TryGetProperty("disposition", out var disposition) ||
            disposition.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var values = disposition.EnumerateObject()
            .Where(property => TryGetBool(disposition, property.Name))
            .Select(property => property.Name)
            .ToArray();
        return values.Length == 0 ? null : JsonSerializer.Serialize(values);
    }

    private static string? GetHdrFormat(JsonElement stream)
    {
        var hdrValues = new List<string>();
        var colorTransfer = GetNullableString(stream, "color_transfer");
        if (colorTransfer is not null &&
            (string.Equals(colorTransfer, "smpte2084", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(colorTransfer, "arib-std-b67", StringComparison.OrdinalIgnoreCase)))
        {
            hdrValues.Add(colorTransfer);
        }

        if (stream.TryGetProperty("side_data_list", out var sideData) &&
            sideData.ValueKind == JsonValueKind.Array)
        {
            foreach (var data in sideData.EnumerateArray())
            {
                var type = GetNullableString(data, "side_data_type");
                if (!string.IsNullOrWhiteSpace(type) &&
                    (type.Contains("HDR", StringComparison.OrdinalIgnoreCase) ||
                     type.Contains("Mastering display", StringComparison.OrdinalIgnoreCase) ||
                     type.Contains("Content light", StringComparison.OrdinalIgnoreCase) ||
                     type.Contains("Dolby Vision", StringComparison.OrdinalIgnoreCase)))
                {
                    hdrValues.Add(type);
                }
            }
        }

        return hdrValues.Count == 0
            ? null
            : string.Join("; ", hdrValues.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static long? GetDurationMilliseconds(JsonElement format)
    {
        var duration = GetNullableString(format, "duration");
        if (duration is null ||
            !decimal.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ||
            seconds < 0 ||
            seconds > long.MaxValue / 1000m)
        {
            return null;
        }

        var milliseconds = decimal.Round(seconds * 1000m, 0, MidpointRounding.AwayFromZero);
        return milliseconds <= long.MaxValue ? (long)milliseconds : null;
    }

    private static double? GetFrameRate(JsonElement stream)
    {
        var value = GetNullableString(stream, "avg_frame_rate");
        if (value is null)
        {
            return null;
        }

        var parts = value.Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length == 2 &&
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator) &&
            denominator != 0)
        {
            var result = numerator / denominator;
            return double.IsFinite(result) ? result : null;
        }

        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var direct) &&
            double.IsFinite(direct)
            ? direct
            : null;
    }

    private static string? GetTag(JsonElement stream, string name)
    {
        if (stream.ValueKind != JsonValueKind.Object ||
            !stream.TryGetProperty("tags", out var tags) ||
            tags.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (tags.TryGetProperty(name, out var exact))
        {
            return GetNullableString(tags, name);
        }

        foreach (var property in tags.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    var text = property.Value.GetString();
                    return string.IsNullOrWhiteSpace(text) ? null : text;
                }

                return null;
            }
        }

        return null;
    }

    private static string? GetNullableString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(propertyName, out var value) ||
            value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        return value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False
            ? value.ToString()
            : null;
    }

    private static int? GetNullableInt32(JsonElement element, string propertyName)
    {
        var text = GetNullableString(element, propertyName);
        return text is not null &&
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static long? GetNullableInt64(JsonElement element, string propertyName)
    {
        var text = GetNullableString(element, propertyName);
        return text is not null &&
            long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static bool TryGetBool(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.Number => value.TryGetInt32(out var number) && number != 0,
            _ => false
        };
    }
}
