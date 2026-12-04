// Copyright (c) 2026 MyVidLib. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root.

namespace MyVidLib.Domain.Media;

/// <summary>
/// Représente un film (œuvre standalone).
/// Hérite de MediaWork via TPH (Table Per Hierarchy).
/// </summary>
public class Movie : MediaWork
{
    public int? ReleaseYear { get; set; }
}