// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Economy.Serialization;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Validation;

namespace Carbon.Economy.Chests;

/// <summary>
/// The validated, immutable server-only loot of village and shrine chests, compiled from
/// <c>resources/config/village_chests.json</c> (ADR-072).
/// </summary>
public sealed class VillageChestTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "village_chests.json";

    private readonly VillageChestDocument _document;
    private readonly Dictionary<VillageBuildingRole, VillageChestBuilding> _buildings;

    private VillageChestTable(VillageChestDocument document, Dictionary<VillageBuildingRole, VillageChestBuilding> buildings)
    {
        _document = document;
        _buildings = buildings;
    }

    /// <summary>Gets the share of villages, in percent, whose chests stay empty.</summary>
    public int EmptyVillagePercent => _document.EmptyVillagePercent;

    /// <summary>Gets the fewest chests filled in a village that has any.</summary>
    public int MinStockedChests => _document.MinStockedChests;

    /// <summary>Gets the most chests filled in one village.</summary>
    public int MaxStockedChests => _document.MaxStockedChests;

    /// <summary>Finds the rules of a building; stalls and plazas have none.</summary>
    public bool TryGet(VillageBuildingRole role, out VillageChestBuilding building) => _buildings.TryGetValue(role, out building!);

    /// <summary>Parses, validates and compiles a <c>village_chests.json</c> document against <paramref name="items"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static VillageChestTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        VillageChestDocument d = RuleDocumentReader.Read(json, EconomyJsonContext.Default.VillageChestDocument, FileName);

        Require(d.Version >= 1, "version must be >= 1");
        Require(IsPercent(d.EmptyVillagePercent), "emptyVillagePercent must be 0..100");
        Require(d.MinStockedChests >= 1 && d.MaxStockedChests >= d.MinStockedChests && d.MaxStockedChests <= 64, "stocked chests must be 1..64");

        return new VillageChestTable(d, new Dictionary<VillageBuildingRole, VillageChestBuilding>
        {
            [VillageBuildingRole.House] = Compile(d.House, items, "house"),
            [VillageBuildingRole.Smithy] = Compile(d.Smithy, items, "smithy"),
            [VillageBuildingRole.Store] = Compile(d.Store, items, "store"),
            [VillageBuildingRole.OreExchange] = Compile(d.OreExchange, items, "oreExchange"),
            [VillageBuildingRole.FoodMarket] = Compile(d.FoodMarket, items, "foodMarket"),
            [VillageBuildingRole.Shrine] = Compile(d.Shrine, items, "shrine"),
        });
    }

    private static VillageChestBuilding Compile(VillageChestBuildingEntry entry, ItemCatalog items, string name)
    {
        ChestLootPool pool = ChestLootPool.Compile(entry.Loot, items, FileName, $"{name} chest");
        Require(IsPercent(entry.ChancePercent), $"{name} chancePercent must be 0..100");
        Require(entry.MinRolls >= 1 && entry.MaxRolls >= entry.MinRolls && entry.MaxRolls <= ChestState.SlotCount,
            $"{name} rolls must be 1..{ChestState.SlotCount}");
        Require(IsPercent(entry.UpgradeChancePercent) && (entry.UpgradeChancePercent == 0 || entry.MaxUpgradeLevel is >= 1 and <= 9),
            $"{name} needs upgradeChancePercent 0..100 and, with a chance, maxUpgradeLevel 1..9");
        Require(IsPercent(entry.EnchantChancePercent) && IsPercent(entry.SecondEnchantChancePercent), $"{name} enchant chances must be 0..100");
        Require(entry.EnchantChancePercent == 0 || AreRankWeights(entry.EnchantRankWeights),
            $"{name} needs {EnchantmentCatalog.MaxRank} enchantRankWeights, at least one above 0");

        return new VillageChestBuilding
        {
            ChancePercent = entry.ChancePercent,
            MinRolls = entry.MinRolls,
            MaxRolls = entry.MaxRolls,
            UpgradeChancePercent = entry.UpgradeChancePercent,
            MaxUpgradeLevel = entry.MaxUpgradeLevel,
            EnchantChancePercent = entry.EnchantChancePercent,
            SecondEnchantChancePercent = entry.SecondEnchantChancePercent,
            EnchantRankWeights = [.. entry.EnchantRankWeights],
            Pool = pool,
        };
    }

    private static bool AreRankWeights(IReadOnlyList<int> weights)
    {
        if (weights.Count != EnchantmentCatalog.MaxRank)
        {
            return false;
        }

        long total = 0;
        foreach (int weight in weights)
        {
            if (weight is < 0 or > 100_000)
            {
                return false;
            }

            total += weight;
        }

        return total > 0;
    }

    private static bool IsPercent(int value) => value is >= 0 and <= 100;

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{FileName}: {problem}.");
        }
    }
}
