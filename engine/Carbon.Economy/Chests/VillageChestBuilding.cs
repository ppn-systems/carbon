// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Economy.Chests;

/// <summary>The validated rules of the chests of one building.</summary>
public sealed record VillageChestBuilding
{
    /// <summary>Gets the chance, in percent, that a chest is filled.</summary>
    public required int ChancePercent { get; init; }

    /// <summary>Gets the fewest stacks.</summary>
    public required int MinRolls { get; init; }

    /// <summary>Gets the most stacks.</summary>
    public required int MaxRolls { get; init; }

    /// <summary>Gets the chance, in percent, of forge levels on gear.</summary>
    public required int UpgradeChancePercent { get; init; }

    /// <summary>Gets the most forge levels.</summary>
    public required int MaxUpgradeLevel { get; init; }

    /// <summary>Gets the chance, in percent, of an enchant on gear.</summary>
    public required int EnchantChancePercent { get; init; }

    /// <summary>Gets the chance, in percent, of a second enchant line.</summary>
    public required int SecondEnchantChancePercent { get; init; }

    /// <summary>Gets the weights of the enchant ranks I..V.</summary>
    public required ImmutableArray<int> EnchantRankWeights { get; init; }

    /// <summary>Gets what the chest may hold.</summary>
    public required ChestLootPool Pool { get; init; }
}
