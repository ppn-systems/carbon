// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Seasons;

/// <summary>JSON shape of <c>resources/config/seasons.json</c> (server-only, ADR-109).</summary>
public sealed class SeasonCalendarDocument
{
    /// <summary>Gets or sets the document version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the chance that a same-level kill during an event also drops a token.</summary>
    public float TokenDropChance { get; set; }

    /// <summary>Gets or sets how many stages below the player a monster may be and still count as same level.</summary>
    public int TokenLevelGap { get; set; }

    /// <summary>Gets or sets the event windows.</summary>
    public List<SeasonDateEntry> Events { get; set; } = [];
}
