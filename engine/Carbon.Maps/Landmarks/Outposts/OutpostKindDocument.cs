// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>Who holds one kind of outpost.</summary>
public sealed class OutpostKindDocument
{
    /// <summary>Gets or sets the species ids guards are picked from.</summary>
    public required List<string> Guards { get; init; }

    /// <summary>Gets or sets the species id of the leader.</summary>
    public required string Leader { get; init; }
}
