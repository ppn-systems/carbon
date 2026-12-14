// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;

namespace Carbon.Application.Bounties;

/// <summary>
/// Validated, immutable target and reward ID pools for daily bounty contract generation (ADR-077).
/// Built from <see cref="MonsterCatalog"/> and <see cref="ItemCatalog"/> or <see cref="Default"/> in unit tests.
/// </summary>
public sealed class BountyBoardPolicy
{
    private const ushort DefaultBossRewardItemId = 362;

    /// <summary>Default fallback policy used when catalogs are omitted in unit tests.</summary>
    public static BountyBoardPolicy Default { get; } = new(
        [101, 102, 103, 104, 105],
        [141, 142, 143, 144],
        [6, 7, 102, 105, 254],
        [108, 109, 114, 115, 116, 145],
        [160, 161, 356, 357, 358, 359, 362],
        DefaultBossRewardItemId);

    /// <summary>Initializes a new instance of the <see cref="BountyBoardPolicy"/> class.</summary>
    public BountyBoardPolicy(
        ImmutableArray<ushort> overworldTargets,
        ImmutableArray<ushort> cavernTargets,
        ImmutableArray<ushort> materialTargets,
        ImmutableArray<ushort> bossOrEliteTargets,
        ImmutableArray<ushort> bonusRewardItems,
        ushort bossRewardItemId)
        : this(overworldTargets, overworldTargets, overworldTargets, cavernTargets, materialTargets, bossOrEliteTargets, bonusRewardItems, bossRewardItemId)
    {
    }

    private BountyBoardPolicy(
        ImmutableArray<ushort> bronzeTargets,
        ImmutableArray<ushort> ironTargets,
        ImmutableArray<ushort> overworldTargets,
        ImmutableArray<ushort> cavernTargets,
        ImmutableArray<ushort> materialTargets,
        ImmutableArray<ushort> bossOrEliteTargets,
        ImmutableArray<ushort> bonusRewardItems,
        ushort bossRewardItemId)
    {
        if (bronzeTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Bronze targets must not be empty.", nameof(bronzeTargets));
        }

        if (ironTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Iron targets must not be empty.", nameof(ironTargets));
        }

        if (overworldTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Overworld targets must not be empty.", nameof(overworldTargets));
        }

        if (cavernTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Cavern targets must not be empty.", nameof(cavernTargets));
        }

        if (materialTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Material targets must not be empty.", nameof(materialTargets));
        }

        if (bossOrEliteTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Boss/elite targets must not be empty.", nameof(bossOrEliteTargets));
        }

        if (bonusRewardItems.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Bonus reward items must not be empty.", nameof(bonusRewardItems));
        }

        this.BronzeTargets = bronzeTargets;
        this.IronTargets = ironTargets;
        this.OverworldTargets = overworldTargets;
        this.CavernTargets = cavernTargets;
        this.MaterialTargets = materialTargets;
        this.BossOrEliteTargets = bossOrEliteTargets;
        this.BonusRewardItems = bonusRewardItems;
        this.BossRewardItemId = bossRewardItemId != 0 ? bossRewardItemId : DefaultBossRewardItemId;
    }

    /// <summary>Gets the Bronze-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> BronzeTargets { get; }

    /// <summary>Gets the Iron-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> IronTargets { get; }

    /// <summary>Gets the overworld monster archetype IDs.</summary>
    public ImmutableArray<ushort> OverworldTargets { get; }

    /// <summary>Gets the cavern monster archetype IDs.</summary>
    public ImmutableArray<ushort> CavernTargets { get; }

    /// <summary>Gets the deliverable material item IDs.</summary>
    public ImmutableArray<ushort> MaterialTargets { get; }

    /// <summary>Gets the boss or elite monster archetype IDs.</summary>
    public ImmutableArray<ushort> BossOrEliteTargets { get; }

    /// <summary>Gets the bonus consumable/material reward item IDs.</summary>
    public ImmutableArray<ushort> BonusRewardItems { get; }

    /// <summary>Gets the fixed bonus reward item ID for boss/elite contracts.</summary>
    public ushort BossRewardItemId { get; }

    /// <summary>Returns the monster archetype target pool for <paramref name="tier"/>.</summary>
    public ImmutableArray<ushort> GetTargetsForTier(BountyTier tier) => tier switch
    {
        BountyTier.Bronze => this.BronzeTargets,
        BountyTier.Iron => this.IronTargets,
        BountyTier.Silver => this.CavernTargets,
        BountyTier.Gold or _ => this.BossOrEliteTargets,
    };

    /// <summary>
    /// Builds a validated <see cref="BountyBoardPolicy"/> from live <see cref="MonsterCatalog"/> and
    /// <see cref="ItemCatalog"/> definitions, falling back to <see cref="Default"/> for any empty bucket.
    /// </summary>
    public static BountyBoardPolicy FromCatalogs(MonsterCatalog? monsters, ItemCatalog? items)
    {
        ImmutableArray<ushort> bronze = Default.OverworldTargets;
        ImmutableArray<ushort> iron = Default.OverworldTargets;
        ImmutableArray<ushort> overworld = Default.OverworldTargets;
        ImmutableArray<ushort> cavern = Default.CavernTargets;
        ImmutableArray<ushort> bosses = Default.BossOrEliteTargets;

        if (monsters is not null)
        {
            HashSet<ushort> bronzeSet = [];
            HashSet<ushort> ironSet = [];
            HashSet<ushort> overworldSet = [];
            HashSet<ushort> cavernSet = [];
            HashSet<ushort> bossSet = [];

            ReadOnlySpan<MonsterDefinition> defs = monsters.Definitions;
            for (int i = 0; i < defs.Length; i++)
            {
                MonsterDefinition def = defs[i];
                if (def.ArchetypeId == 0)
                {
                    continue;
                }

                if (def.IsBoss || def.IsElite)
                {
                    _ = bossSet.Add(def.ArchetypeId);
                    continue;
                }

                bool isCavern = PrefersBiome(def.PreferredBiomes, BiomeKind.Cavern);
                if (isCavern || def.MinLevel >= 18)
                {
                    _ = cavernSet.Add(def.ArchetypeId);
                }

                if (!isCavern)
                {
                    _ = overworldSet.Add(def.ArchetypeId);
                    if (def.MinLevel <= 12)
                    {
                        _ = bronzeSet.Add(def.ArchetypeId);
                    }
                }

                if (def.MinLevel is >= 6 and <= 28)
                {
                    _ = ironSet.Add(def.ArchetypeId);
                }
            }

            if (overworldSet.Count > 0)
            {
                overworld = ToSortedImmutableArray(overworldSet);
            }

            bronze = bronzeSet.Count > 0 ? ToSortedImmutableArray(bronzeSet) : overworld;
            iron = ironSet.Count > 0 ? ToSortedImmutableArray(ironSet) : overworld;

            if (cavernSet.Count > 0)
            {
                cavern = ToSortedImmutableArray(cavernSet);
            }

            if (bossSet.Count > 0)
            {
                bosses = ToSortedImmutableArray(bossSet);
            }
        }

        ImmutableArray<ushort> materials = Default.MaterialTargets;
        ImmutableArray<ushort> rewards = Default.BonusRewardItems;
        ushort bossRewardId = Default.BossRewardItemId;

        if (items is not null)
        {
            HashSet<ushort> materialSet = [];
            HashSet<ushort> rewardSet = [];
            ushort foundBossReward = 0;

            ReadOnlySpan<ItemCatalogEntry> allItems = items.All;
            for (int i = 0; i < allItems.Length; i++)
            {
                ItemCatalogEntry entry = allItems[i];
                if (entry.Id == 0U || entry.Id > ushort.MaxValue)
                {
                    continue;
                }

                ushort id = (ushort)entry.Id;
                if (entry.Category == ItemCategory.Resource && entry.MaxStack > 1)
                {
                    _ = materialSet.Add(id);
                }

                if (entry.Category is ItemCategory.Consumable or ItemCategory.Resource && entry.MaxStack > 1)
                {
                    _ = rewardSet.Add(id);
                }

                if (id == DefaultBossRewardItemId)
                {
                    foundBossReward = id;
                }
            }

            if (materialSet.Count > 0)
            {
                materials = ToSortedImmutableArray(materialSet);
            }

            if (rewardSet.Count > 0)
            {
                rewards = ToSortedImmutableArray(rewardSet);
                if (foundBossReward == 0)
                {
                    foundBossReward = rewards[0];
                }
            }

            if (foundBossReward != 0)
            {
                bossRewardId = foundBossReward;
            }
        }

        return new BountyBoardPolicy(bronze, iron, overworld, cavern, materials, bosses, rewards, bossRewardId);
    }

    private static bool PrefersBiome(IReadOnlyList<BiomeKind> biomes, BiomeKind target)
    {
        for (int i = 0; i < biomes.Count; i++)
        {
            if (biomes[i] == target)
            {
                return true;
            }
        }

        return false;
    }

    private static ImmutableArray<ushort> ToSortedImmutableArray(HashSet<ushort> set)
    {
        ushort[] arr = new ushort[set.Count];
        set.CopyTo(arr);
        Array.Sort(arr);
        return [.. arr];
    }
}
