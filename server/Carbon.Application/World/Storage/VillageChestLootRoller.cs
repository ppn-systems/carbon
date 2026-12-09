// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Rolls Minecraft-style themed loot into newly materialized Overworld village and shrine chests (ADR-072),
/// scattering 3–8 stacks across random slots with role-appropriate supplies, tools, potions, ores, and rare
/// forge-upgraded or enchanted gear. Pure per call; never touches client prediction or world deltas directly.
/// </summary>
internal static class VillageChestLootRoller
{
    /// <summary>Maximum number of village chests populated with loot inside any single village site.</summary>
    public const int MaxStockedChestsPerVillage = 4;

    private readonly record struct LootEntry(string Code, int Weight, int MinQty, int MaxQty);

    private static readonly int[] s_smithyEnchantRankWeights = [70, 25, 5, 0, 0];
    private static readonly int[] s_shrineEnchantRankWeights = [45, 35, 15, 5, 0];

    private static readonly LootEntry[] s_housePool =
    [
        new("bread", 22, 1, 4),
        new("berries", 22, 2, 6),
        new("wheat", 22, 2, 6),
        new("wood_log", 22, 3, 8),
        new("wood_plank", 22, 2, 6),
        new("plant_fiber", 22, 3, 8),
        new("cooked_meat", 12, 1, 3),
        new("stew", 12, 1, 2),
        new("rope", 12, 1, 3),
        new("cloth", 12, 1, 3),
        new("leather", 12, 1, 3),
        new("coal", 12, 2, 5),
        new("small_health_potion", 12, 1, 2),
        new("wild_mushroom", 12, 2, 4),
        new("wood_axe", 5, 1, 1),
        new("stone_pickaxe", 5, 1, 1),
        new("leather_boots", 5, 1, 1),
        new("leather_cap", 5, 1, 1),
        new("mana_tonic", 5, 1, 2),
        new("enchant_scroll_minor", 5, 1, 1),
    ];

    private static readonly LootEntry[] s_smithyPool =
    [
        new("copper_ore", 20, 2, 6),
        new("iron_ore", 20, 2, 5),
        new("coal", 20, 3, 8),
        new("charcoal", 20, 2, 6),
        new("iron_nails", 20, 2, 6),
        new("crude_iron", 20, 1, 4),
        new("stone_brick", 20, 2, 6),
        new("copper_ingot", 12, 1, 4),
        new("iron_ingot", 12, 1, 3),
        new("bread", 12, 1, 3),
        new("cooked_meat", 12, 1, 2),
        new("copper_sword", 6, 1, 1),
        new("iron_sword", 6, 1, 1),
        new("iron_axe", 6, 1, 1),
        new("stone_pickaxe", 6, 1, 1),
        new("iron_helmet", 6, 1, 1),
        new("iron_chestplate", 6, 1, 1),
        new("iron_leggings", 6, 1, 1),
        new("iron_boots", 6, 1, 1),
        new("forge_ward_scroll", 6, 1, 1),
        new("rough_gem", 6, 1, 2),
    ];

    private static readonly LootEntry[] s_storePool =
    [
        new("bread", 20, 2, 4),
        new("berries", 20, 2, 6),
        new("cloth", 20, 2, 5),
        new("leather", 20, 1, 4),
        new("rope", 20, 1, 4),
        new("wood_plank", 20, 2, 6),
        new("small_health_potion", 12, 1, 3),
        new("mana_tonic", 12, 1, 2),
        new("silk_bandage", 12, 1, 3),
        new("resin_salve", 12, 1, 2),
        new("slime_gel", 12, 2, 4),
        new("beast_pelt", 12, 1, 3),
        new("berry_herb", 12, 2, 4),
        new("rough_gem", 5, 1, 2),
        new("enchant_scroll_minor", 5, 1, 1),
        new("hunting_bow", 5, 1, 1),
        new("leather_tunic", 5, 1, 1),
    ];

    private static readonly LootEntry[] s_oreExchangePool =
    [
        new("stone_chunk", 22, 4, 10),
        new("copper_ore", 22, 3, 7),
        new("iron_ore", 22, 2, 6),
        new("coal", 22, 3, 8),
        new("stone_brick", 22, 2, 6),
        new("copper_ingot", 12, 2, 5),
        new("iron_ingot", 12, 1, 4),
        new("rough_gem", 12, 1, 3),
        new("gold_ore", 12, 1, 3),
        new("charcoal", 12, 2, 5),
        new("silverthorn_ore", 5, 1, 2),
        new("gold_ingot", 5, 1, 2),
        new("stone_pickaxe", 5, 1, 1),
        new("crystal_pickaxe", 5, 1, 1),
    ];

    private static readonly LootEntry[] s_foodMarketPool =
    [
        new("bread", 24, 2, 5),
        new("berries", 24, 3, 8),
        new("wheat", 24, 3, 8),
        new("cooked_meat", 24, 1, 4),
        new("wild_mushroom", 24, 2, 5),
        new("coconut", 24, 1, 3),
        new("roast_meat", 12, 1, 3),
        new("stew", 12, 1, 2),
        new("slime_jelly", 12, 1, 3),
        new("berry_herb", 12, 2, 5),
        new("glowcap", 12, 1, 3),
        new("arcane_pie", 5, 1, 2),
        new("slime_jelly_preserve", 5, 1, 2),
    ];

    private static readonly LootEntry[] s_shrinePool =
    [
        new("mana_crystal", 18, 1, 4),
        new("arcane_dust", 18, 2, 5),
        new("rough_gem", 18, 1, 3),
        new("bone_dust", 18, 2, 5),
        new("greater_health_potion", 18, 1, 2),
        new("mana_tonic", 18, 1, 3),
        new("arcane_pie", 18, 1, 2),
        new("gold_ingot", 12, 1, 4),
        new("steel_ingot", 12, 1, 3),
        new("enchant_scroll_minor", 12, 1, 2),
        new("cleansing_scroll", 12, 1, 1),
        new("reroll_scroll", 12, 1, 1),
        new("ember_tonic", 12, 1, 2),
        new("enchant_scroll_greater", 6, 1, 1),
        new("crystal_pickaxe", 6, 1, 1),
        new("bone_bow", 6, 1, 1),
        new("arcane_staff", 6, 1, 1),
        new("slime_ring", 6, 1, 1),
        new("blood_amulet", 6, 1, 1),
        new("forge_ward_scroll", 6, 1, 1),
    ];

    /// <summary>
    /// Decides whether a chest in site (<paramref name="siteX"/>, <paramref name="siteY"/>) should spawn with loot
    /// (enforcing Minecraft-style per-village cap and per-role probabilities; 25% of villages roll 0 stocked chests)
    /// and rolls its stacks when selected. <see cref="VillageBuildingRole.Shrine"/> chests always roll loot.
    /// </summary>
    public static bool TryRollForSite(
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
        ArgumentNullException.ThrowIfNull(rules);

        if (role == VillageBuildingRole.Shrine)
        {
            chest = Roll(role, tileX, tileY, rules, in entropyKey);
            return !chest.IsEmpty;
        }

        DeterministicRandom siteRng = entropyKey.CreateRandom(GameplayDomain.ChestLoot, (ulong)Chunk2D.PackKey(siteX, siteY), 0x56494C4C414745UL);
        int budget = siteRng.NextInt(0, 100) < 25 ? 0 : siteRng.NextInt(2, MaxStockedChestsPerVillage + 1);
        if (alreadySeededInSite >= budget)
        {
            chest = new ChestState();
            return false;
        }

        int chancePercent = ChancePercentFor(role);
        if (chancePercent <= 0)
        {
            chest = new ChestState();
            return false;
        }

        ulong packedTile = ((ulong)(uint)tileX << 32) | (uint)tileY;
        DeterministicRandom chanceRng = entropyKey.CreateRandom(GameplayDomain.ChestLoot, packedTile, ((ulong)role << 8) | 1UL);
        if (chanceRng.NextInt(0, 100) >= chancePercent)
        {
            chest = new ChestState();
            return false;
        }

        chest = Roll(role, tileX, tileY, rules, in entropyKey);
        return !chest.IsEmpty;
    }

    /// <summary>Rolls themed random stacks into a fresh <see cref="ChestState"/> for (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public static ChestState Roll(
        VillageBuildingRole role,
        int tileX,
        int tileY,
        ItemRules rules,
        in GameplayKey entropyKey)
    {
        ArgumentNullException.ThrowIfNull(rules);

        ulong packedTile = ((ulong)(uint)tileX << 32) | (uint)tileY;
        DeterministicRandom random = entropyKey.CreateRandom(GameplayDomain.ChestLoot, packedTile, (ulong)role);
        ChestState chest = new();

        (LootEntry[] pool, int minRolls, int maxRolls) = PoolFor(role);
        int totalWeight = SumWeight(pool);
        if (totalWeight <= 0)
        {
            return chest;
        }

        Span<byte> slots = stackalloc byte[ChestState.SlotCount];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = (byte)i;
        }

        // Shuffle slots so rolled stacks scatter across the 18 chest cells like Minecraft containers.
        for (int i = slots.Length - 1; i > 0; i--)
        {
            int swap = random.NextInt(0, i + 1);
            (slots[i], slots[swap]) = (slots[swap], slots[i]);
        }

        int rollCount = Math.Clamp(random.NextInt(minRolls, maxRolls + 1), 1, ChestState.SlotCount);
        int cursor = 0;
        for (int r = 0; r < rollCount && cursor < slots.Length; r++)
        {
            LootEntry entry = PickWeighted(pool, totalWeight, ref random);
            if (!rules.ItemCatalog.TryGetByCode(entry.Code, out ItemCatalogEntry? item) ||
                item.Id == 0U ||
                item.Id > ushort.MaxValue)
            {
                continue;
            }

            StoredItemSlot stack = CreateSlot(role, item, in entry, rules, ref random);
            if (!stack.IsEmpty)
            {
                chest.SetSlot(slots[cursor++], in stack);
            }
        }

        return chest;
    }

    private static int ChancePercentFor(VillageBuildingRole role) => role switch
    {
        VillageBuildingRole.Smithy => 70,
        VillageBuildingRole.Store
        or VillageBuildingRole.OreExchange
        or VillageBuildingRole.FoodMarket => 50,
        VillageBuildingRole.House => 45,
        VillageBuildingRole.Stall
        or VillageBuildingRole.Plaza
        or VillageBuildingRole.Shrine
        or _ => 0,
    };

    private static (LootEntry[] Pool, int MinRolls, int MaxRolls) PoolFor(VillageBuildingRole role) => role switch
    {
        VillageBuildingRole.Smithy => (s_smithyPool, 3, 5),
        VillageBuildingRole.Store => (s_storePool, 2, 4),
        VillageBuildingRole.OreExchange => (s_oreExchangePool, 2, 4),
        VillageBuildingRole.FoodMarket => (s_foodMarketPool, 2, 4),
        VillageBuildingRole.Shrine => (s_shrinePool, 4, 6),
        VillageBuildingRole.House or VillageBuildingRole.Stall or VillageBuildingRole.Plaza or _ => (s_housePool, 2, 4),
    };

    private static int SumWeight(LootEntry[] pool)
    {
        int sum = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            sum += Math.Max(0, pool[i].Weight);
        }

        return sum;
    }

    private static LootEntry PickWeighted(LootEntry[] pool, int totalWeight, ref DeterministicRandom random)
    {
        int roll = random.NextInt(0, totalWeight);
        for (int i = 0; i < pool.Length; i++)
        {
            int w = Math.Max(0, pool[i].Weight);
            if (roll < w)
            {
                return pool[i];
            }

            roll -= w;
        }

        return pool[^1];
    }

    private static StoredItemSlot CreateSlot(
        VillageBuildingRole role,
        ItemCatalogEntry item,
        in LootEntry entry,
        ItemRules rules,
        ref DeterministicRandom random)
    {
        int min = Math.Max(1, entry.MinQty);
        int max = Math.Max(min, entry.MaxQty);
        int qty = Math.Clamp(random.NextInt(min, max + 1), 1, Math.Max(1, item.MaxStack));

        if (item.MaxDurability <= 0f)
        {
            // Keep FreshnessSeconds = 0 so stored food stays fresh until a player claims it into their bag.
            return new StoredItemSlot((ushort)item.Id, qty);
        }

        ulong instanceId = random.NextULong();
        if (instanceId == 0UL)
        {
            instanceId = 1UL;
        }

        byte upgradeLevel = RollUpgradeLevel(role, ref random);
        ItemEnchantments enchants = RollEnchantments(role, item, rules, ref random);
        float durability = rules.Items.TryGet(item.Id, out ItemArchetype? archetype) && archetype is not null
            ? ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, archetype, upgradeLevel)
            : item.MaxDurability;

        return new StoredItemSlot(
            (ushort)item.Id,
            Quantity: 1,
            InstanceId: instanceId,
            Durability: durability,
            UpgradeLevel: upgradeLevel,
            FreshnessSeconds: 0f,
            EnchantLines: enchants.PackedLines,
            EnchantCount: enchants.AppliedCount);
    }

    private static byte RollUpgradeLevel(VillageBuildingRole role, ref DeterministicRandom random) => role switch
    {
        VillageBuildingRole.Smithy => random.NextInt(0, 100) < 20 ? (byte)random.NextInt(1, 3) : (byte)0,
        VillageBuildingRole.Shrine => random.NextInt(0, 100) < 35 ? (byte)random.NextInt(1, 4) : (byte)0,
        VillageBuildingRole.House
        or VillageBuildingRole.Store
        or VillageBuildingRole.Stall
        or VillageBuildingRole.Plaza
        or VillageBuildingRole.OreExchange
        or VillageBuildingRole.FoodMarket
        or _ => 0,
    };

    private static ItemEnchantments RollEnchantments(
        VillageBuildingRole role,
        ItemCatalogEntry item,
        ItemRules rules,
        ref DeterministicRandom random)
    {
        if (role is not (VillageBuildingRole.Smithy or VillageBuildingRole.Shrine) ||
            !rules.Items.TryGet(item.Id, out ItemArchetype? archetype) ||
            archetype is null)
        {
            return ItemEnchantments.None;
        }

        ItemEnchantments enchants = ItemEnchantments.None;
        if (role == VillageBuildingRole.Smithy)
        {
            if (random.NextInt(0, 100) < 15 &&
                rules.Enchantments.TryRollLine(archetype, item.Tier, in enchants, s_smithyEnchantRankWeights, ref random, out EnchantLine line))
            {
                _ = enchants.TryAppend(line, out enchants);
            }

            return enchants;
        }

        if (random.NextInt(0, 100) < 35 &&
            rules.Enchantments.TryRollLine(archetype, item.Tier, in enchants, s_shrineEnchantRankWeights, ref random, out EnchantLine first))
        {
            _ = enchants.TryAppend(first, out enchants);
            if (random.NextInt(0, 100) < 15 &&
                rules.Enchantments.TryRollLine(archetype, item.Tier, in enchants, s_shrineEnchantRankWeights, ref random, out EnchantLine second))
            {
                _ = enchants.TryAppend(second, out enchants);
            }
        }

        return enchants;
    }
}
