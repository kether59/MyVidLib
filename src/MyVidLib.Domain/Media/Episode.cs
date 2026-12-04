// Copyright (c) 2026 MyVidLib. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root.

namespace MyVidLib.Domain.Media;

/// <summary>
/// Représente un épisode rattaché obligatoirement à une série et à une saison.
/// Hérite de MediaWork via TPH (Table Per Hierarchy).
/// SeasonId est obligatoire pour un épisode.
/// </summary>
public class Episode : MediaWork
{
    public int? InternalEpisodeNumber { get; set; }

    public EpisodeType EpisodeType { get; set; }

    /// <summary>
    /// Identifiant de la saison à laquelle l'épisode appartient. Obligatoire.
    /// Si la saison réelle est inconnue, référence la saison technique Unknown de la série.
    /// </summary>
    public Guid SeasonId { get; set; }

    /// <summary>Navigation vers la saison.</summary>
    public virtual Season? Season { get; set; }
}