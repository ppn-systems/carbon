// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>What changes from one floor of <c>tower.json</c> upwards.</summary>
public sealed record TowerHeightEntry
{
    /// <summary>Gets or sets the first floor it holds for.</summary>
    public int FromFloor { get; set; }

    /// <summary>Gets or sets the monsters on a floor without a boss.</summary>
    public int Monsters { get; set; }

    /// <summary>Gets or sets the monsters beside a boss.</summary>
    public int Escort { get; set; }

    /// <summary>Gets or sets the gold of a floor passed for the first time.</summary>
    public long Gold { get; set; }

    /// <summary>Gets or sets the gold on top in the chest of a fifth floor.</summary>
    public long ChestGold { get; set; }

    /// <summary>Gets or sets how many things a chest draws.</summary>
    public int Picks { get; set; }

    /// <summary>Gets or sets the gem kinds of <c>gems.json</c> the height's chests draw from.</summary>
    public IReadOnlyList<string> GemKinds { get; set; } = [];

    /// <summary>Gets or sets the level of the gem a tenth floor holds for certain.</summary>
    public int SureGemLevel { get; set; }

    /// <summary>Gets or sets the chest's table.</summary>
    public IReadOnlyList<TowerLootEntry> Chest { get; set; } = [];
}
