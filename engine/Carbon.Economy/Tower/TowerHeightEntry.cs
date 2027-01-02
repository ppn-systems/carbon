// Copyright (c) 2026 PPN Systems. All rights reserved.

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

    /// <summary>Gets or sets the code of the bag a fifth floor pays.</summary>
    public string Bag { get; set; } = string.Empty;

    /// <summary>Gets or sets the code of the gem bag a tenth floor pays besides.</summary>
    public string GemBag { get; set; } = string.Empty;
}
