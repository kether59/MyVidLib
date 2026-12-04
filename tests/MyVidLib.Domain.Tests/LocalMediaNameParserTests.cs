using MyVidLib.Domain.Media;

namespace MyVidLib.Domain.Tests;

public sealed class LocalMediaNameParserTests
{
    [Fact]
    public void Parse_SeasonEpisodePattern_ExtractsEpisodeWithoutMarkingItAsValidated()
    {
        var result = LocalMediaNameParser.Parse(
            "The.Office.US.S02E03.1080p.mkv",
            @"The Office\Season 2\The.Office.US.S02E03.1080p.mkv");

        Assert.Equal("The Office US", result.SuggestedTitle);
        Assert.Equal("The Office", result.SuggestedSeriesTitle);
        Assert.Equal(WorkType.Episode, result.SuggestedWorkType);
        Assert.Equal(2, result.SuggestedSeasonNumber);
        Assert.Equal(SeasonKind.Normal, result.SuggestedSeasonKind);
        Assert.Equal(3, result.SuggestedEpisodeNumber);
        Assert.Equal(MediaIdentificationStatus.Proposed, result.Status);
    }

    [Fact]
    public void Parse_YearAndReleaseTag_ProposesMovieAndYear()
    {
        var result = LocalMediaNameParser.Parse("Interstellar.2014.1080p.mkv", "Interstellar.2014.1080p.mkv");

        Assert.Equal("Interstellar", result.SuggestedTitle);
        Assert.Equal(2014, result.SuggestedReleaseYear);
        Assert.Equal(WorkType.Movie, result.SuggestedWorkType);
        Assert.NotEqual(MediaIdentificationStatus.Accepted, result.Status);
    }

    [Fact]
    public void Parse_TrailingNumberWithoutSeason_LeavesTypeSeasonAndSeriesForReview()
    {
        var result = LocalMediaNameParser.Parse(
            "Naruto Shippuden 145.mkv",
            @"Anime\Naruto Shippuden 145.mkv");

        Assert.Equal("Naruto Shippuden", result.SuggestedTitle);
        Assert.Null(result.SuggestedWorkType);
        Assert.Null(result.SuggestedSeriesTitle);
        Assert.Equal(145, result.SuggestedEpisodeNumber);
        Assert.Null(result.SuggestedSeasonNumber);
        Assert.Null(result.SuggestedSeasonKind);
        Assert.Contains(
            nameof(MediaIdentificationProposal.SuggestedWorkType),
            result.AmbiguousFields);
        Assert.Contains(
            nameof(MediaIdentificationProposal.SuggestedEpisodeType),
            result.AmbiguousFields);
        Assert.Contains(
            nameof(MediaIdentificationProposal.SuggestedSeasonNumber),
            result.AmbiguousFields);
        Assert.Equal(MediaIdentificationStatus.NeedsReview, result.Status);
    }

    [Fact]
    public void Parse_SpecialWordOnly_IsNotTreatedAsCertainEpisodeType()
    {
        var result = LocalMediaNameParser.Parse("Mon.Anime.Special.mkv", "Mon.Anime.Special.mkv");

        Assert.Equal("Mon Anime", result.SuggestedTitle);
        Assert.Null(result.SuggestedWorkType);
        Assert.Null(result.SuggestedEpisodeType);
        Assert.Contains("special-marker", result.Evidence);
        Assert.Contains(
            nameof(MediaIdentificationProposal.SuggestedSeriesTitle),
            result.AmbiguousFields);
        Assert.Equal(MediaIdentificationStatus.NeedsReview, result.Status);
    }

    [Fact]
    public void Parse_ConflictingFilenameAndFolderSeasons_LeavesSeasonUnknown()
    {
        var result = LocalMediaNameParser.Parse(
            "Show.S02E03.mkv",
            @"Show\Season 1\Show.S02E03.mkv");

        Assert.Null(result.SuggestedSeasonNumber);
        Assert.Null(result.SuggestedSeasonKind);
        Assert.Contains(
            nameof(MediaIdentificationProposal.SuggestedSeasonNumber),
            result.AmbiguousFields);
        Assert.Equal(3, result.SuggestedEpisodeNumber);
        Assert.Equal(MediaIdentificationStatus.NeedsReview, result.Status);
    }
}
