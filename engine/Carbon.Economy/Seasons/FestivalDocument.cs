// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Seasons;

/// <summary>JSON shape of <c>resources/config/festival.json</c>, synced to clients (ADR-109 D3, D4, D5).</summary>
public sealed class FestivalDocument
{
    /// <summary>Gets or sets the document version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the Skyhaven tile X of the festival keeper.</summary>
    public int KeeperTileX { get; set; }

    /// <summary>Gets or sets the Skyhaven tile Y of the festival keeper.</summary>
    public int KeeperTileY { get; set; }

    /// <summary>Gets or sets the pause between one player's fireworks.</summary>
    public float FireworkCooldownSeconds { get; set; }

    /// <summary>Gets or sets one entry per season.</summary>
    public List<FestivalEntry> Festivals { get; set; } = [];
}
