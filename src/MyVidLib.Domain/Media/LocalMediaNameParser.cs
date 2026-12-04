using System.Text.RegularExpressions;

namespace MyVidLib.Domain.Media;

public sealed record LocalMediaIdentificationResult(
    string? SuggestedTitle,
    int? SuggestedReleaseYear,
    WorkType? SuggestedWorkType,
    string? SuggestedSeriesTitle,
    int? SuggestedSeasonNumber,
    SeasonKind? SuggestedSeasonKind,
    int? SuggestedEpisodeNumber,
    EpisodeType? SuggestedEpisodeType,
    MediaIdentificationStatus Status,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<string> AmbiguousFields);

/// <summary>
/// Extracts cautious identification hints from a filename and its relative parent folders.
/// </summary>
public static class LocalMediaNameParser
{
    public const string Version = "1";

    private static readonly Regex SeasonEpisodePattern = new(
        @"(?<![A-Za-z0-9])S(?<season>\d{1,2})[ ._-]*E(?<episode>\d{1,3})(?!\d)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex XEpisodePattern = new(
        @"(?<!\d)(?<season>\d{1,2})x(?<episode>\d{1,3})(?!\d)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex SeasonFolderPattern = new(
        @"(?:^|[\\/])Season[ ._-]*(?<season>\d{1,2})(?:[\\/]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex YearPattern = new(
        @"(?<!\d)(?<year>(?:19|20)\d{2})(?!\d)",
        RegexOptions.CultureInvariant);
    private static readonly Regex TrailingNumberPattern = new(
        @"(?:^|[ ._-])(?<episode>\d{1,3})$",
        RegexOptions.CultureInvariant);
    private static readonly Regex ReleaseSuffixPattern = new(
        @"(?:[ ._-]+)(?:\d{3,4}p|x26[45]|h\.?26[45]|hevc|web[ ._-]?dl|bluray|blu[ ._-]?ray|webrip|hdtv|aac|dts)(?:[ ._-].*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex OavMarkerPattern = new(
        @"(?:^|[ ._\-\[\]()])(?:OVA|OAV)(?:$|[ ._\-\[\]()])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex SpecialMarkerPattern = new(
        @"(?:^|[ ._\-\[\]()])Special(?:$|[ ._\-\[\]()])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex WhitespacePattern = new(@"\s+", RegexOptions.CultureInvariant);

    public static LocalMediaIdentificationResult Parse(string fileName, string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(relativePath);

        var stem = RemoveExtension(fileName);
        stem = RemoveReleaseSuffix(stem);
        var seasonEpisodeMatch = SeasonEpisodePattern.Match(stem);
        if (!seasonEpisodeMatch.Success)
        {
            seasonEpisodeMatch = XEpisodePattern.Match(stem);
        }

        var seasonFolderMatch = SeasonFolderPattern.Match(relativePath);
        var seasonFromFolder = seasonFolderMatch.Success
            ? int.Parse(seasonFolderMatch.Groups["season"].Value, System.Globalization.CultureInfo.InvariantCulture)
            : (int?)null;

        if (seasonEpisodeMatch.Success)
        {
            var season = int.Parse(
                seasonEpisodeMatch.Groups["season"].Value,
                System.Globalization.CultureInfo.InvariantCulture);
            var episode = int.Parse(
                seasonEpisodeMatch.Groups["episode"].Value,
                System.Globalization.CultureInfo.InvariantCulture);
            var ambiguities = new List<string>();
            SeasonKind? seasonKind = season == 0 ? SeasonKind.Special : SeasonKind.Normal;
            if (seasonFromFolder.HasValue && seasonFromFolder.Value != season)
            {
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedSeasonNumber));
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedSeasonKind));
                season = -1;
                seasonKind = null;
            }

            var title = CleanTitle(stem[..seasonEpisodeMatch.Index]);
            var evidence = new List<string> { "season-episode-pattern" };
            if (seasonFromFolder.HasValue)
            {
                evidence.Add("season-folder");
            }

            if (string.IsNullOrWhiteSpace(GetSeriesTitle(relativePath)))
            {
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedSeriesTitle));
            }

            return Result(
                title,
                null,
                WorkType.Episode,
                GetSeriesTitle(relativePath),
                season >= 0 ? season : null,
                seasonKind,
                episode,
                EpisodeType.Standard,
                ambiguities,
                evidence);
        }

        var oavMatch = OavMarkerPattern.Match(stem);
        var specialMatch = SpecialMarkerPattern.Match(stem);
        if (oavMatch.Success || specialMatch.Success)
        {
            var marker = oavMatch.Success ? oavMatch : specialMatch;
            var title = CleanTitle(stem.Remove(marker.Index, marker.Length));
            var episodeType = oavMatch.Success ? EpisodeType.OAV : EpisodeType.Special;
            var ambiguities = new List<string>();
            if (!oavMatch.Success)
            {
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedWorkType));
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedEpisodeType));
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedSeasonKind));
            }

            ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedSeasonNumber));
            var seriesTitle = GetSeriesTitle(relativePath);
            if (seriesTitle is null)
            {
                ambiguities.Add(nameof(MediaIdentificationProposal.SuggestedSeriesTitle));
            }

            return Result(
                title,
                null,
                oavMatch.Success ? WorkType.Episode : null,
                seriesTitle,
                oavMatch.Success ? 0 : null,
                oavMatch.Success ? SeasonKind.Special : null,
                null,
                oavMatch.Success ? episodeType : null,
                ambiguities,
                [oavMatch.Success ? "oav-marker" : "special-marker"]);
        }

        var yearMatch = YearPattern.Match(stem);
        if (yearMatch.Success)
        {
            var title = CleanTitle(stem[..yearMatch.Index]);
            if (!string.IsNullOrWhiteSpace(title))
            {
                return Result(
                    title,
                    int.Parse(yearMatch.Groups["year"].Value, System.Globalization.CultureInfo.InvariantCulture),
                    WorkType.Movie,
                    null,
                    null,
                    null,
                    null,
                    null,
                    [],
                    ["year-pattern"]);
            }
        }

        var cleanedStem = CleanTitle(stem);
        var trailingNumberMatch = TrailingNumberPattern.Match(cleanedStem);
        if (trailingNumberMatch.Success)
        {
            var title = CleanTitle(cleanedStem[..trailingNumberMatch.Index]);
            var ambiguities = new List<string>
            {
                nameof(MediaIdentificationProposal.SuggestedWorkType),
                nameof(MediaIdentificationProposal.SuggestedEpisodeType),
                nameof(MediaIdentificationProposal.SuggestedSeasonNumber),
                nameof(MediaIdentificationProposal.SuggestedSeriesTitle)
            };

            return Result(
                title,
                null,
                null,
                null,
                null,
                null,
                int.Parse(
                    trailingNumberMatch.Groups["episode"].Value,
                    System.Globalization.CultureInfo.InvariantCulture),
                null,
                ambiguities,
                ["trailing-number-possible-episode"]);
        }

        var genericAmbiguities = string.IsNullOrWhiteSpace(cleanedStem)
            ? Array.Empty<string>()
            : new[] { nameof(MediaIdentificationProposal.SuggestedWorkType) };
        return Result(
            string.IsNullOrWhiteSpace(cleanedStem) ? null : cleanedStem,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            genericAmbiguities,
            []);
    }

    private static LocalMediaIdentificationResult Result(
        string? title,
        int? year,
        WorkType? workType,
        string? seriesTitle,
        int? season,
        SeasonKind? seasonKind,
        int? episode,
        EpisodeType? episodeType,
        IReadOnlyList<string> ambiguities,
        IReadOnlyList<string> evidence)
    {
        var status = title is null && workType is null
            ? MediaIdentificationStatus.Unidentified
            : ambiguities.Count > 0
                ? MediaIdentificationStatus.NeedsReview
                : MediaIdentificationStatus.Proposed;

        return new LocalMediaIdentificationResult(
            title,
            year,
            workType,
            seriesTitle,
            season,
            seasonKind,
            episode,
            episodeType,
            status,
            evidence,
            ambiguities);
    }

    private static string RemoveExtension(string fileName)
    {
        var separator = Math.Max(fileName.LastIndexOf('\\'), fileName.LastIndexOf('/'));
        var dot = fileName.LastIndexOf('.');
        return dot > separator ? fileName[..dot] : fileName;
    }

    private static string RemoveReleaseSuffix(string value)
    {
        var stripped = ReleaseSuffixPattern.Replace(value, string.Empty);
        var bracket = stripped.LastIndexOf('[');
        if (bracket >= 0 && stripped.EndsWith(']'))
        {
            stripped = stripped[..bracket];
        }

        return stripped.TrimEnd(' ', '.', '_', '-');
    }

    private static string CleanTitle(string value)
    {
        var title = value
            .Replace('.', ' ')
            .Replace('_', ' ')
            .Replace('-', ' ')
            .Trim();
        return WhitespacePattern.Replace(title, " ");
    }

    private static string? GetSeriesTitle(string relativePath)
    {
        var segments = relativePath
            .Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
        {
            return null;
        }

        var seasonIndex = Array.FindIndex(
            segments,
            segment => SeasonFolderPattern.IsMatch($"\\{segment}\\"));
        if (seasonIndex < 0)
        {
            return null;
        }

        var seriesSegmentIndex = seasonIndex - 1;
        return seriesSegmentIndex < 0
            ? null
            : CleanTitle(segments[seriesSegmentIndex]);
    }
}
