// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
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
    private const int MythrilLevel = 35;
    private const ushort DefaultBossRewardItemId = 362;
    private const ushort DefaultLuckyTicketItemId = 369;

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
        : this(
            overworldTargets,
            overworldTargets,
            overworldTargets,
            overworldTargets,
            cavernTargets,
            cavernTargets,
            bossOrEliteTargets,
            bossOrEliteTargets,
            overworldTargets,
            cavernTargets,
            materialTargets,
            bossOrEliteTargets,
            bonusRewardItems,
            bossRewardItemId,
            DefaultLuckyTicketItemId)
    {
    }

    private BountyBoardPolicy(
        ImmutableArray<ushort> woodTargets,
        ImmutableArray<ushort> bronzeTargets,
        ImmutableArray<ushort> ironTargets,
        ImmutableArray<ushort> silverTargets,
        ImmutableArray<ushort> goldTargets,
        ImmutableArray<ushort> platinumTargets,
        ImmutableArray<ushort> mythrilTargets,
        ImmutableArray<ushort> mythicTargets,
        ImmutableArray<ushort> overworldTargets,
        ImmutableArray<ushort> cavernTargets,
        ImmutableArray<ushort> materialTargets,
        ImmutableArray<ushort> bossOrEliteTargets,
        ImmutableArray<ushort> bonusRewardItems,
        ushort bossRewardItemId,
        ushort luckyTicketItemId)
    {
        if (woodTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Wood targets must not be empty.", nameof(woodTargets));
        }

        if (bronzeTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Bronze targets must not be empty.", nameof(bronzeTargets));
        }

        if (ironTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Iron targets must not be empty.", nameof(ironTargets));
        }

        if (silverTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Silver targets must not be empty.", nameof(silverTargets));
        }

        if (goldTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Gold targets must not be empty.", nameof(goldTargets));
        }

        if (platinumTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Platinum targets must not be empty.", nameof(platinumTargets));
        }

        if (mythrilTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Mythril targets must not be empty.", nameof(mythrilTargets));
        }

        if (mythicTargets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Mythic targets must not be empty.", nameof(mythicTargets));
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

        this.WoodTargets = woodTargets;
        this.BronzeTargets = bronzeTargets;
        this.IronTargets = ironTargets;
        this.SilverTargets = silverTargets;
        this.GoldTargets = goldTargets;
        this.PlatinumTargets = platinumTargets;
        this.MythrilTargets = mythrilTargets;
        this.MythicTargets = mythicTargets;
        this.OverworldTargets = overworldTargets;
        this.CavernTargets = cavernTargets;
        this.MaterialTargets = materialTargets;
        this.BossOrEliteTargets = bossOrEliteTargets;
        this.BonusRewardItems = bonusRewardItems;
        this.BossRewardItemId = bossRewardItemId != 0 ? bossRewardItemId : DefaultBossRewardItemId;
        this.LuckyTicketItemId = luckyTicketItemId != 0 ? luckyTicketItemId : DefaultLuckyTicketItemId;
    }

    /// <summary>Gets the Wood-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> WoodTargets { get; }

    /// <summary>Gets the Bronze-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> BronzeTargets { get; }

    /// <summary>Gets the Iron-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> IronTargets { get; }

    /// <summary>Gets the Silver-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> SilverTargets { get; }

    /// <summary>Gets the Gold-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> GoldTargets { get; }

    /// <summary>Gets the Platinum-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> PlatinumTargets { get; }

    /// <summary>Gets the Mythril-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> MythrilTargets { get; }

    /// <summary>Gets the Mythic-rank monster archetype IDs.</summary>
    public ImmutableArray<ushort> MythicTargets { get; }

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

    /// <summary>Gets the Lucky Spin Ticket item ID rolled by mystery bounty payouts.</summary>
    public ushort LuckyTicketItemId { get; }

    /// <summary>Returns the monster archetype target pool for <paramref name="tier"/>.</summary>
    public ImmutableArray<ushort> GetTargetsForTier(BountyTier tier) => tier switch
    {
        BountyTier.Wood => this.WoodTargets,
        BountyTier.Bronze => this.BronzeTargets,
        BountyTier.Iron => this.IronTargets,
        BountyTier.Silver => this.SilverTargets,
        BountyTier.Gold => this.GoldTargets,
        BountyTier.Platinum => this.PlatinumTargets,
        BountyTier.Mythril => this.MythrilTargets,
        BountyTier.Mythic or _ => this.MythicTargets,
    };

    /// <summary>
    /// The objective of a contract of a slot whose kind is <paramref name="slotKind"/> that names <paramref name="targetId"/>:
    /// a hunt is called a cavern hunt exactly when its species lives there.
    /// </summary>
    public BountyObjectiveKind ObjectiveFor(BountyObjectiveKind slotKind, ushort targetId) =>
        slotKind is BountyObjectiveKind.KillOverworldMonster or BountyObjectiveKind.KillCavernMonster
            ? this.CavernTargets.Contains(targetId) ? BountyObjectiveKind.KillCavernMonster : BountyObjectiveKind.KillOverworldMonster
            : slotKind;

    /// <summary>
    /// Builds a validated <see cref="BountyBoardPolicy"/> from live <see cref="MonsterCatalog"/> and
    /// <see cref="ItemCatalog"/> definitions, falling back to <see cref="Default"/> for any empty bucket.
    /// </summary>
    public static BountyBoardPolicy FromCatalogs(MonsterCatalog? monsters, ItemCatalog? items, SpawningConfig? spawning = null)
    {
        ImmutableArray<ushort> wood = Default.OverworldTargets;
        ImmutableArray<ushort> bronze = Default.OverworldTargets;
        ImmutableArray<ushort> iron = Default.OverworldTargets;
        ImmutableArray<ushort> silver = Default.OverworldTargets;
        ImmutableArray<ushort> gold = Default.CavernTargets;
        ImmutableArray<ushort> platinum = Default.CavernTargets;
        ImmutableArray<ushort> mythril = Default.BossOrEliteTargets;
        ImmutableArray<ushort> mythic = Default.BossOrEliteTargets;
        ImmutableArray<ushort> overworld = Default.OverworldTargets;
        ImmutableArray<ushort> cavern = Default.CavernTargets;
        ImmutableArray<ushort> bosses = Default.BossOrEliteTargets;

        if (monsters is not null)
        {
            HashSet<ushort> woodSet = [];
            HashSet<ushort> bronzeSet = [];
            HashSet<ushort> ironSet = [];
            HashSet<ushort> silverSet = [];
            HashSet<ushort> goldSet = [];
            HashSet<ushort> platinumSet = [];
            HashSet<ushort> mythrilSet = [];
            HashSet<ushort> eliteSet = [];
            HashSet<ushort> mythicSet = [];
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
                    if (def.IsBoss)
                    {
                        _ = mythicSet.Add(def.ArchetypeId);
                        if (def.ReachesLevel(MythrilLevel) && HasSurfaceLair(spawning, def.Id))
                        {
                            _ = mythrilSet.Add(def.ArchetypeId);
                        }
                    }
                    else if (def.ReachesLevel(MythrilLevel))
                    {
                        _ = eliteSet.Add(def.ArchetypeId);
                    }

                    continue;
                }

                if (PrefersBiome(def.PreferredBiomes, BiomeKind.Cavern))
                {
                    _ = cavernSet.Add(def.ArchetypeId);
                }
                else
                {
                    _ = overworldSet.Add(def.ArchetypeId);
                }

                Admit(woodSet, BountyTier.Wood, def);
                Admit(bronzeSet, BountyTier.Bronze, def);
                Admit(ironSet, BountyTier.Iron, def);
                Admit(silverSet, BountyTier.Silver, def);
                Admit(goldSet, BountyTier.Gold, def);
                Admit(platinumSet, BountyTier.Platinum, def);
            }

            if (overworldSet.Count > 0)
            {
                overworld = ToSortedImmutableArray(overworldSet);
            }

            if (cavernSet.Count > 0)
            {
                cavern = ToSortedImmutableArray(cavernSet);
            }

            if (bossSet.Count > 0)
            {
                bosses = ToSortedImmutableArray(bossSet);
            }

            wood = woodSet.Count > 0 ? ToSortedImmutableArray(woodSet) : overworld;
            bronze = bronzeSet.Count > 0 ? ToSortedImmutableArray(bronzeSet) : overworld;
            iron = ironSet.Count > 0 ? ToSortedImmutableArray(ironSet) : overworld;
            silver = silverSet.Count > 0 ? ToSortedImmutableArray(silverSet) : overworld;
            gold = goldSet.Count > 0 ? ToSortedImmutableArray(goldSet) : cavern;
            platinum = platinumSet.Count > 0 ? ToSortedImmutableArray(platinumSet) : cavern;
            mythril = mythrilSet.Count > 0 ? ToSortedImmutableArray(mythrilSet)
                : eliteSet.Count > 0 ? ToSortedImmutableArray(eliteSet) : bosses;
            mythic = mythicSet.Count > 0 ? ToSortedImmutableArray(mythicSet) : bosses;
        }

        ImmutableArray<ushort> materials = Default.MaterialTargets;
        ImmutableArray<ushort> rewards = Default.BonusRewardItems;
        ushort bossRewardId = Default.BossRewardItemId;
        ushort luckyTicketId = DefaultLuckyTicketItemId;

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

                if (string.Equals(entry.Code, "lucky_spin_ticket", StringComparison.Ordinal))
                {
                    luckyTicketId = id;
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

        return new BountyBoardPolicy(
            wood,
            bronze,
            iron,
            silver,
            gold,
            platinum,
            mythril,
            mythic,
            overworld,
            cavern,
            materials,
            bosses,
            rewards,
            bossRewardId,
            luckyTicketId);
    }

    private static void Admit(HashSet<ushort> pool, BountyTier tier, MonsterDefinition def)
    {
        if (BountyRankLevels.Admits(tier, def.MinLevel))
        {
            _ = pool.Add(def.ArchetypeId);
        }
    }

    // A lair on land: the cavern crypt is underground and the leviathan's deep water allows no fight from a boat.
    private static bool HasSurfaceLair(SpawningConfig? spawning, string monsterId)
    {
        for (int i = 0; i < (spawning?.LandBossLairs.Count ?? 0); i++)
        {
            BossLairConfig lair = spawning!.LandBossLairs[i];
            if (lair.LairChance > 0f && string.Equals(lair.Monster, monsterId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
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
