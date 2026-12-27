// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Economy.Loot;
using Carbon.Items.Definitions;

namespace Carbon.BalanceSim;

/// <summary>Where the character gets the materials it misses: the monsters and veins to farm and the boss to seek.</summary>
internal sealed class FarmPlan(BalanceContent content, GearLadder ladder, CraftPlanner planner, CharacterState state, VeinField veins)
{
    /// <summary>The target index that means a vein; its level is the vein's index in the field.</summary>
    public const ushort MiningTarget = ushort.MaxValue;

    /// <summary>How many stages above its own the character still reaches a monster or a vein.</summary>
    public const int ReachStages = 3;

    private readonly GameEconomy _economy = content.Economy;
    private readonly List<SpawnTable> _landTables = [.. content.Creatures.Spawning.SpawnTables];
    private readonly MonsterDefinition[] _landBosses = BossesOf(content);
    private readonly List<(ushort Index, int Level)> _targets = [];

    /// <summary>Gets the monsters and veins to farm.</summary>
    public IReadOnlyList<(ushort Index, int Level)> Targets => _targets;

    /// <summary>Gets the material only a boss drops that is wanted first, or 0.</summary>
    public uint WantedBossDrop { get; private set; }

    /// <summary>Gets the land bosses of the config.</summary>
    public IReadOnlyList<MonsterDefinition> LandBosses => _landBosses;

    /// <summary>Forgets every target before the wants are worked out again.</summary>
    public void Clear()
    {
        _targets.Clear();
        this.WantedBossDrop = 0U;
    }

    /// <summary>Banks materials of the coming kits while their low-cap monsters still drop them without penalty.</summary>
    public void BankExpiringKitMaterials(int currentKitTier)
    {
        if (currentKitTier < 1 || currentKitTier >= ladder.TierCount)
        {
            return;
        }

        // Look ahead to upcoming gear tiers while low-cap biome monsters are still inside their no-penalty stage window.
        int maxLookaheadTier = Math.Min(ladder.TierCount, currentKitTier + 4);
        Dictionary<uint, long> upcomingNeeds = this.ComputeKitMaterialNeeds(currentKitTier + 1, maxLookaheadTier);
        int grace = _economy.Config.ItemDropLevelPenalty.GraceGap;
        foreach ((uint itemId, long needed) in upcomingNeeds)
        {
            if (state.Stock.Count(itemId) >= Math.Min(Purse.KeepPerMaterial, needed))
            {
                continue;
            }

            if (this.FarmSource(itemId) is { } source &&
                source.Index != MiningTarget &&
                source.Level >= state.Hero.Level - grace &&
                source.Level <= state.Hero.Level + ReachStages)
            {
                MonsterDefinition def = content.Creatures.Catalog.GetDefinition(source.Index);
                if (def.MaxLevel < 100 && def.MaxLevel <= state.Hero.Level + 18 && !_targets.Contains(source))
                {
                    _targets.Add(source);
                }
            }
        }
    }

    /// <summary>Queues every material of an item that neither the stock nor a craft covers.</summary>
    public void QueueAllMissing(uint targetItemId)
    {
        foreach ((uint matId, long needed) in this.ComputeItemMaterialNeeds(targetItemId, 1L))
        {
            if (state.Stock.Count(matId) < needed && !planner.TryPlan(state.Stock, [(matId, needed)], state.Hero.Level, out _, allowVendorBuy: false))
            {
                this.Queue(matId);
            }
        }
    }

    /// <summary>Queues where to get one missing material.</summary>
    public void Queue(uint itemId)
    {
        if (this.FarmSource(itemId) is { } source)
        {
            if (!_targets.Contains(source))
            {
                _targets.Add(source);
            }
        }
        else if (this.WantedBossDrop == 0U)
        {
            this.WantedBossDrop = itemId;
        }
    }

    /// <summary>Scores how easily a missing material is had: veins first, then nearby monsters, then bosses.</summary>
    public int Score(uint itemId)
    {
        if (this.FarmSource(itemId) is { } source)
        {
            return source.Index == MiningTarget ? 10_000 : 1_000 - Math.Max(0, state.Hero.Level - source.Level);
        }

        foreach (MonsterDefinition boss in _landBosses)
        {
            if (_economy.Loot.TryGet(boss.LootTableId, out LootTable? table) && Drops(table, itemId, state.Hero.Level))
            {
                return 500;
            }
        }

        return -1;
    }

    // Where to farm a missing material: its veins when it is a reachable vein ore, else the land monster species whose
    // loot table drops it at the highest reachable stage (within the hero's level + ReachStages).
    /// <summary>Gets where to farm a material, or nothing when only a boss or nobody drops it.</summary>
    public (ushort Index, int Level)? FarmSource(uint itemId)
    {
        int maxReach = state.Hero.Level + ReachStages;
        for (int v = 0; v < veins.Veins.Count; v++)
        {
            if (veins.Veins[v].MinLevel <= maxReach && _economy.Items.ResolveId(veins.Veins[v].Ore) == itemId)
            {
                return (MiningTarget, v);
            }
        }

        MonsterCatalog catalog = content.Creatures.Catalog;
        (ushort Index, int Level)? best = null;
        foreach (SpawnTable spawnTable in _landTables)
        {
            foreach (SpawnTableEntry entry in spawnTable.Entries)
            {
                ushort index = catalog.GetIndex(entry.Monster);
                foreach (ushort source in catalog.TryGetEliteVariant(index, out ushort elite) ? new[] { index, elite } : [index])
                {
                    MonsterDefinition def = catalog.GetDefinition(source);
                    if (!_economy.Loot.TryGet(def.LootTableId, out LootTable? table))
                    {
                        continue;
                    }

                    int maxMonsterLevel = def.HasLevelCap ? def.MaxLevel : maxReach;
                    int maxTableLevel = table.MaxLevel >= 100 ? maxReach : table.MaxLevel;
                    int top = Math.Min(maxReach, Math.Min(maxMonsterLevel, maxTableLevel));
                    for (int level = top; level >= Math.Max(def.MinLevel, table.MinLevel); level--)
                    {
                        if (best is { } found && found.Level >= level)
                        {
                            break;
                        }

                        if (catalog.GetDefinition(index).IsSpawnableAt(level) && Drops(table, itemId, level))
                        {
                            best = (index, level);
                            break;
                        }
                    }
                }
            }
        }

        return best;
    }

    /// <summary>Gets whether a loot table drops an item at a level.</summary>
    public static bool Drops(LootTable table, uint itemId, int level)
    {
        foreach (LootEntry entry in table.Guaranteed)
        {
            if (entry.ItemId == itemId && entry.AllowsLevel(level))
            {
                return true;
            }
        }

        foreach (LootEntry entry in table.Weighted)
        {
            if (entry.ItemId == itemId && entry.AllowsLevel(level) && entry.Weight > 0)
            {
                return true;
            }
        }

        return false;
    }

    private Dictionary<uint, long> ComputeItemMaterialNeeds(uint rootItemId, long rootQty)
    {
        Dictionary<uint, long> needs = [];
        void Accumulate(uint itemId, long qty, int depth)
        {
            if (qty <= 0 || depth > 6)
            {
                return;
            }

            if (_economy.Items.TryGet(itemId, out ItemCatalogEntry? entry) && entry.Category == ItemCategory.Resource && !entry.VendorBuyable)
            {
                needs[itemId] = needs.GetValueOrDefault(itemId) + qty;
            }

            foreach (Items.Crafting.CraftingRecipe recipe in _economy.Recipes.All)
            {
                if (recipe.Output.ItemId != itemId)
                {
                    continue;
                }

                long crafts = (qty + recipe.Output.Quantity - 1) / recipe.Output.Quantity;
                foreach (Items.Crafting.RecipeIngredient ing in recipe.Ingredients)
                {
                    Accumulate(ing.ItemId, ing.Quantity * crafts, depth + 1);
                }

                break;
            }
        }

        Accumulate(rootItemId, rootQty, 0);
        return needs;
    }

    private Dictionary<uint, long> ComputeKitMaterialNeeds(int fromTier, int toTier)
    {
        Dictionary<uint, long> needs = [];
        for (int tier = fromTier; tier <= toTier; tier++)
        {
            for (int s = 0; s < GearLadder.Slots.Length; s++)
            {
                if (ladder.Kit(tier, s) is { } piece)
                {
                    foreach ((uint itemId, long qty) in this.ComputeItemMaterialNeeds(piece.Id, 1L))
                    {
                        needs[itemId] = needs.GetValueOrDefault(itemId) + qty;
                    }
                }
            }
        }

        return needs;
    }

    private static MonsterDefinition[] BossesOf(BalanceContent content)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
        List<MonsterDefinition> bosses = [];
        foreach (BossLairConfig lair in content.Creatures.Spawning.LandBossLairs)
        {
            bosses.Add(catalog.GetDefinition(catalog.GetIndex(lair.Monster)));
        }

        return [.. bosses];
    }
}
