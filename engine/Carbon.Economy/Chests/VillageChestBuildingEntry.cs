// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy.Treasure;

namespace Carbon.Economy.Chests;

/// <summary>JSON shape of the chests of one building in <c>village_chests.json</c>.</summary>
public sealed record VillageChestBuildingEntry
{
    /// <summary>Gets or sets the chance, in percent, that a chest of this building is filled.</summary>
    public int ChancePercent { get; set; }

    /// <summary>Gets or sets the fewest stacks.</summary>
    public int MinRolls { get; set; }

    /// <summary>Gets or sets the most stacks.</summary>
    public int MaxRolls { get; set; }

    /// <summary>Gets or sets the chance, in percent, that a piece of gear has forge levels.</summary>
    public int UpgradeChancePercent { get; set; }

    /// <summary>Gets or sets the most forge levels such a piece has.</summary>
    public int MaxUpgradeLevel { get; set; }

    /// <summary>Gets or sets the chance, in percent, that a piece of gear is enchanted.</summary>
    public int EnchantChancePercent { get; set; }

    /// <summary>Gets or sets the chance, in percent, that an enchanted piece has a second line.</summary>
    public int SecondEnchantChancePercent { get; set; }

    /// <summary>Gets or sets the weights of the enchant ranks I..V.</summary>
    public IReadOnlyList<int> EnchantRankWeights { get; set; } = [];

    /// <summary>Gets or sets what the chest may hold.</summary>
    public IReadOnlyList<TreasureLootEntry> Loot { get; set; } = [];
}
