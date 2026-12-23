// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Seasons;

/// <summary>One season of <c>festival.json</c>.</summary>
public sealed class FestivalEntry
{
    /// <summary>Gets or sets the season code.</summary>
    public string Season { get; set; } = string.Empty;

    /// <summary>Gets or sets the item code of the season's token.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>Gets or sets the monster archetype that wears the festival costume.</summary>
    public ushort CostumeMonster { get; set; }

    /// <summary>Gets or sets what the keeper gives for tokens.</summary>
    public List<FestivalOfferEntry> Offers { get; set; } = [];

    /// <summary>Gets or sets the decorations hung in Skyhaven while the season runs.</summary>
    public List<FestivalDecorationEntry> Decorations { get; set; } = [];
}
