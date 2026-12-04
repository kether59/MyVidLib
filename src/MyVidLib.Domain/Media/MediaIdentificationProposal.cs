namespace MyVidLib.Domain.Media;

/// <summary>
/// Résultat persistant du parsing local d'un fichier, distinct d'une association fichier/œuvre.
/// </summary>
public class MediaIdentificationProposal
{
    public Guid Id { get; set; }

    public Guid MediaFileId { get; set; }

    public string? SuggestedTitle { get; set; }

    public int? SuggestedReleaseYear { get; set; }

    public WorkType? SuggestedWorkType { get; set; }

    public string? SuggestedSeriesTitle { get; set; }

    public int? SuggestedSeasonNumber { get; set; }

    public SeasonKind? SuggestedSeasonKind { get; set; }

    public int? SuggestedEpisodeNumber { get; set; }

    public EpisodeType? SuggestedEpisodeType { get; set; }

    public string EvidenceJson { get; set; } = "[]";

    public string AmbiguousFieldsJson { get; set; } = "[]";

    public MediaIdentificationStatus Status { get; set; }

    public string ParserVersion { get; set; } = string.Empty;

    public bool IsManuallyEdited { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime LastAnalyzedAt { get; set; }

    public Guid? ResolvedMediaWorkId { get; set; }

    public virtual MediaFile? MediaFile { get; set; }

    public virtual MediaWork? ResolvedMediaWork { get; set; }
}
