// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Chests;

/// <summary>
/// Rolls the loot of newly materialized Overworld village and shrine chests (ADR-072): stacks of the building's pool in
/// random slots, at times with forge levels or enchants. Pure per call.
/// </summary>
public static class VillageChestLootRoller
{
    /// <summary>
    /// Decides whether a chest in site (<paramref name="siteX"/>, <paramref name="siteY"/>) is filled, by the limit of its
    /// village and the chance of its building, and rolls its stacks when it is. The limit does not count for shrines.
    /// </summary>
    public static bool TryRollForSite(
        VillageChestTable table,
        VillageBuildingRole role,
        int tileX,
        int tileY,
        int siteX,
        int siteY,
        int alreadySeededInSite,
        ItemRules rules,
        in GameplayKey entropyKey,
        out ChestState chest)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rules);
        chest = new ChestState();

        if (role != VillageBuildingRole.Shrine)
        {
            DeterministicRandom siteRng = entropyKey.CreateRandom(GameplayDomain.ChestLoot, (ulong)Chunk2D.PackKey(siteX, siteY), 0x56494C4C414745UL);
            int budget = siteRng.NextInt(0, 100) < table.EmptyVillagePercent
                ? 0
                : siteRng.NextInt(table.MinStockedChests, table.MaxStockedChests + 1);
            if (alreadySeededInSite >= budget)
            {
                return false;
            }
        }

        if (!table.TryGet(role, out VillageChestBuilding building))
        {
            return false;
        }

        ulong packedTile = (ulong)TileKey.Pack(tileX, tileY);
        DeterministicRandom chanceRng = entropyKey.CreateRandom(GameplayDomain.ChestLoot, packedTile, ((ulong)role << 8) | 1UL);
        if (chanceRng.NextInt(0, 100) >= building.ChancePercent)
        {
            return false;
        }

        chest = Roll(table, role, tileX, tileY, rules, in entropyKey);
        return !chest.IsEmpty;
    }

    /// <summary>Rolls the stacks of the chest at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public static ChestState Roll(
        VillageChestTable table,
        VillageBuildingRole role,
        int tileX,
        int tileY,
        ItemRules rules,
        in GameplayKey entropyKey)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rules);

        ChestState chest = new();
        if (!table.TryGet(role, out VillageChestBuilding building))
        {
            return chest;
        }

        ulong packedTile = (ulong)TileKey.Pack(tileX, tileY);
        DeterministicRandom random = entropyKey.CreateRandom(GameplayDomain.ChestLoot, packedTile, (ulong)role);

        Span<byte> slots = stackalloc byte[ChestState.SlotCount];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = (byte)i;
        }

        // Shuffle the slots so the stacks scatter across the chest.
        for (int i = slots.Length - 1; i > 0; i--)
        {
            int swap = random.NextInt(0, i + 1);
            (slots[i], slots[swap]) = (slots[swap], slots[i]);
        }

        int rollCount = random.NextInt(building.MinRolls, building.MaxRolls + 1);
        for (int r = 0; r < rollCount; r++)
        {
            ChestLootEntry entry = building.Pool.Pick(ref random);

            // A village chest draws a quantity for gear too; without it the same key would give another chest.
            if (entry.Item.MaxDurability > 0f)
            {
                _ = random.NextInt(entry.Min, entry.Max + 1);
            }

            StoredItemSlot stack = entry.RollStack(ref random);
            if (entry.Item.MaxDurability > 0f)
            {
                stack = Forge(building, entry.Item, in stack, rules, ref random);
            }

            chest.SetSlot(slots[r], in stack);
        }

        return chest;
    }

    // The forge levels and enchants of a piece of gear.
    private static StoredItemSlot Forge(
        VillageChestBuilding building,
        ItemCatalogEntry item,
        in StoredItemSlot stack,
        ItemRules rules,
        ref DeterministicRandom random)
    {
        byte upgradeLevel = building.UpgradeChancePercent > 0 && random.NextInt(0, 100) < building.UpgradeChancePercent
            ? (byte)random.NextInt(1, building.MaxUpgradeLevel + 1)
            : (byte)0;
        ItemEnchantments enchants = RollEnchantments(building, item, rules, ref random);
        float durability = rules.Items.TryGet(item.Id, out ItemArchetype? archetype) && archetype is not null
            ? ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, archetype, upgradeLevel)
            : item.MaxDurability;

        return stack with
        {
            Durability = durability,
            UpgradeLevel = upgradeLevel,
            EnchantLines = enchants.PackedLines,
            EnchantCount = enchants.AppliedCount,
        };
    }

    private static ItemEnchantments RollEnchantments(
        VillageChestBuilding building,
        ItemCatalogEntry item,
        ItemRules rules,
        ref DeterministicRandom random)
    {
        ItemEnchantments enchants = ItemEnchantments.None;
        if (building.EnchantChancePercent <= 0 || !rules.Items.TryGet(item.Id, out ItemArchetype? archetype) || archetype is null)
        {
            return enchants;
        }

        ReadOnlySpan<int> rankWeights = building.EnchantRankWeights.AsSpan();
        if (random.NextInt(0, 100) < building.EnchantChancePercent &&
            EnchantPool.TryRollLine(rules.Enchantments, archetype, item.Tier, in enchants, rankWeights, ref random, out EnchantLine first))
        {
            _ = enchants.TryAppend(first, out enchants);
            if (building.SecondEnchantChancePercent > 0 && random.NextInt(0, 100) < building.SecondEnchantChancePercent &&
                EnchantPool.TryRollLine(rules.Enchantments, archetype, item.Tier, in enchants, rankWeights, ref random, out EnchantLine second))
            {
                _ = enchants.TryAppend(second, out enchants);
            }
        }

        return enchants;
    }
}
