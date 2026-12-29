// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Treasure;

/// <summary>The guards and the chest of a wreck or a drowned temple (ADR-211 D3, D4), in <c>treasure.json</c>.</summary>
public sealed record SeaPlaceEntry
{
    /// <summary>Gets or sets the fewest guards, the champion among them.</summary>
    public int MinGuards { get; set; }

    /// <summary>Gets or sets the most guards, the champion among them.</summary>
    public int MaxGuards { get; set; }

    /// <summary>Gets or sets the monsters a guard is drawn from.</summary>
    public IReadOnlyList<string> Guards { get; set; } = [];

    /// <summary>
    /// Gets or sets the part of its health a guard has against one of the same stage on land: whoever fights it is out of
    /// breath within half a minute (ADR-211 D3).
    /// </summary>
    public float HealthShare { get; set; }

    /// <summary>Gets or sets the part of its damage a guard does against one of the same stage on land.</summary>
    public float DamageShare { get; set; }

    /// <summary>Gets or sets how near a guard notices a player, in tiles: short, so that they can be drawn off one by one.</summary>
    public int AggroTiles { get; set; }

    /// <summary>Gets or sets how near a player raises the guards, in tiles.</summary>
    public int RaiseTiles { get; set; }

    /// <summary>Gets or sets how far every player is before the guards are gone, in tiles.</summary>
    public int LeaveTiles { get; set; }

    /// <summary>Gets or sets how far a guard follows from its post, in tiles.</summary>
    public int LeashTiles { get; set; }

    /// <summary>Gets or sets the real hours after a clearing before the guards are back (ADR-211 D4).</summary>
    public float RefillHours { get; set; }

    /// <summary>Gets or sets the chance that a filled chest holds a treasure map (ADR-211 D5).</summary>
    public float MapChance { get; set; }
}
