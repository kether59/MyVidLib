// Copyright (c) 2026 MyVidLib. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root.

using System.ComponentModel.DataAnnotations.Schema;

namespace MyVidLib.Domain.Media;

/// <summary>
/// Entity commune de toutes les œuvres locales en TPH (Table Per Hierarchy).
/// Porte le discriminateur <see cref="WorkType"/> et les colonnes conditionnelles
/// selon la spécialisation (Movie, Series, Episode).
/// </summary>
public abstract class MediaWork
{
    /// <summary>Identité interne stable de l'œuvre.</summary>
    public Guid Id { get; set; }

    /// <summary>Discriminateur de spécialisation : Movie, Series, Episode. Obligatoire.</summary>
    public WorkType WorkType { get; set; }

    /// <summary>Identifiant de la série parente. Obligatoire pour Episode. Null pour Series.</summary>
    public Guid? SeriesWorkId { get; set; }

    /// <summary>Titre interne de l'œuvre.</summary>
    public string? Title { get; set; }

    /// <summary>Titre original de travail.</summary>
    public string? OriginalTitle { get; set; }

    /// <summary>Titre de tri normalisé.</summary>
    public string? SortTitle { get; set; }

    /// <summary>Statut de catalogue (Accessible, Inaccessible, Disabled, Unknown).</summary>
    public CatalogueStatus CatalogueStatus { get; set; }

    /// <summary>Date de création.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Date de dernière modification.</summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Indique si l'œuvre est archivée (suppression logique).</summary>
    public bool IsArchived { get; set; }

    /// <summary>Identifiant du fournisseur ayant fourni les métadonnées. Null pour manuel/local.</summary>
    public Guid? ProviderId { get; set; }

    /// <summary>Navigation vers la série parente (lorsque WorkType = Series ou Episode).</summary>
    public virtual MediaWork? Series { get; set; }

    /// <summary>Navigation vers les fichiers associés via MediaFileAssignment.</summary>
    public virtual ICollection<MediaFileAssignment> MediaFileAssignments { get; set; } = new List<MediaFileAssignment>();

    /// <summary>Navigation vers les relations (en source). Non mappée (relée via MediaWorkRelation).</summary>
    [NotMapped]
    public virtual ICollection<MediaWorkRelation> SourceRelations { get; set; } = new List<MediaWorkRelation>();

    /// <summary>Navigation vers les relations (en cible). Non mappée (relée via MediaWorkRelation).</summary>
    [NotMapped]
    public virtual ICollection<MediaWorkRelation> TargetRelations { get; set; } = new List<MediaWorkRelation>();

    /// <summary>Navigation vers les arcs narratifs.</summary>
    public virtual ICollection<EpisodeStoryArc> EpisodeStoryArcs { get; set; } = new List<EpisodeStoryArc>();

    /// <summary>Navigation vers les identifiants externes fournisseur.</summary>
    public virtual ICollection<MediaWorkExternalId> ExternalIds { get; set; } = new List<MediaWorkExternalId>();

    /// <summary>Navigation vers les métadonnées candidates.</summary>
    public virtual ICollection<MediaWorkMetadata> MetadataCandidates { get; set; } = new List<MediaWorkMetadata>();

    /// <summary>Navigation vers les doublons physiques.</summary>
    public virtual ICollection<MediaFileDuplicate> Duplicates { get; set; } = new List<MediaFileDuplicate>();

    /// <summary>Identification locale proposée pour un fichier physique.</summary>
    public virtual ICollection<MediaIdentificationProposal> IdentificationProposals { get; set; } =
        new List<MediaIdentificationProposal>();

    /// <summary>Navigation vers le suivi de visionnage.</summary>
    public virtual ICollection<WatchProgress> WatchProgresses { get; set; } = new List<WatchProgress>();

    /// <summary>Navigation vers les sessions de visionnage.</summary>
    public virtual ICollection<WatchSession> WatchSessions { get; set; } = new List<WatchSession>();
}
