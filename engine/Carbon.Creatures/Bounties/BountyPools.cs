// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;

namespace Carbon.Creatures.Bounties;

/// <summary>
/// Which monsters a bounty of a rank may name, and which of them live in caverns (ADR-077 D4). A rank means a strength:
/// up to Platinum the level a common species starts at, above it the bosses. A species of the underworld is asked for at
/// Platinum only, as it stands far above the surface whatever level it starts at (ADR-227).
/// </summary>
public sealed class BountyPools
{
    private const int MythrilLevel = 35;

    private readonly ImmutableArray<ImmutableArray<ushort>> _byTier;

    private BountyPools(ImmutableArray<ImmutableArray<ushort>> byTier, ImmutableArray<ushort> cavern)
    {
        _byTier = byTier;
        this.Cavern = cavern;
    }

    /// <summary>Gets the pools that stand in for a rank no monster of the catalog fills.</summary>
    public static BountyPools Default { get; } = Of(
        [101, 102, 103, 104, 105],
        [141, 142, 143, 144],
        [108, 109, 114, 115, 116, 145]);

    /// <summary>Gets the archetype ids of the monsters that live in caverns.</summary>
    public ImmutableArray<ushort> Cavern { get; }

    /// <summary>
    /// Pools named by hand: the ranks up to Silver hunt <paramref name="overworld"/>, Gold and Platinum
    /// <paramref name="cavern"/>, and the two above them <paramref name="bossOrElite"/>.
    /// </summary>
    public static BountyPools Of(ImmutableArray<ushort> overworld, ImmutableArray<ushort> cavern, ImmutableArray<ushort> bossOrElite)
    {
        RequireTargets(overworld, nameof(overworld));
        RequireTargets(cavern, nameof(cavern));
        RequireTargets(bossOrElite, nameof(bossOrElite));
        return new BountyPools([overworld, overworld, overworld, overworld, cavern, cavern, bossOrElite, bossOrElite], cavern);
    }

    /// <summary>The pools of the monsters as they are defined; <paramref name="spawning"/> says which bosses have a lair.</summary>
    public static BountyPools From(MonsterCatalog monsters, SpawningConfig? spawning)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        HashSet<ushort>[] ranks = [[], [], [], [], [], [], [], []];
        HashSet<ushort> elites = [];
        HashSet<ushort> overworld = [];
        HashSet<ushort> cavern = [];
        HashSet<ushort> bosses = [];

        foreach (MonsterDefinition def in monsters.Definitions)
        {
            // The one that follows comes of itself (ADR-231) and no board names it.
            if (def.ArchetypeId == 0 || string.Equals(def.Id, spawning?.Underworld?.Stalker.MonsterId, StringComparison.Ordinal))
            {
                continue;
            }

            if (def.IsBoss || def.IsElite)
            {
                _ = bosses.Add(def.ArchetypeId);
                if (def.IsBoss)
                {
                    _ = ranks[(int)BountyTier.Mythic].Add(def.ArchetypeId);
                    if (def.ReachesLevel(MythrilLevel) && HasSurfaceLair(spawning, def.Id))
                    {
                        _ = ranks[(int)BountyTier.Mythril].Add(def.ArchetypeId);
                    }
                }
                else if (def.ReachesLevel(MythrilLevel))
                {
                    _ = elites.Add(def.ArchetypeId);
                }

                continue;
            }

            _ = (LivesUnderground(def.PreferredBiomes) ? cavern : overworld).Add(def.ArchetypeId);
            if (LivesDeep(def.PreferredBiomes))
            {
                _ = ranks[(int)BountyTier.Platinum].Add(def.ArchetypeId);
                continue;
            }

            for (int tier = 0; tier < ranks.Length; tier++)
            {
                if (Admits((BountyTier)tier, def.MinLevel))
                {
                    _ = ranks[tier].Add(def.ArchetypeId);
                }
            }
        }

        ImmutableArray<ushort> onLand = Filled(overworld, Default.For(BountyTier.Wood));
        ImmutableArray<ushort> below = Filled(cavern, Default.Cavern);
        ImmutableArray<ushort> great = Filled(bosses, Default.For(BountyTier.Mythic));
        return new BountyPools(
            [
                Filled(ranks[(int)BountyTier.Wood], onLand),
                Filled(ranks[(int)BountyTier.Bronze], onLand),
                Filled(ranks[(int)BountyTier.Iron], onLand),
                Filled(ranks[(int)BountyTier.Silver], onLand),
                Filled(ranks[(int)BountyTier.Gold], below),
                Filled(ranks[(int)BountyTier.Platinum], below),
                Filled(ranks[(int)BountyTier.Mythril], Filled(elites, great)),
                Filled(ranks[(int)BountyTier.Mythic], great),
            ],
            below);
    }

    /// <summary>The archetype ids a bounty of <paramref name="tier"/> may name.</summary>
    public ImmutableArray<ushort> For(BountyTier tier) =>
        (int)tier < _byTier.Length ? _byTier[(int)tier] : _byTier[(int)BountyTier.Mythic];

    // The levels a common species may start at, wherever it lives. The ranks above Platinum name bosses, not levels.
    private static bool Admits(BountyTier tier, int minLevel) => tier switch
    {
        BountyTier.Wood => minLevel <= 6,
        BountyTier.Bronze => minLevel <= 12,
        BountyTier.Iron => minLevel is >= 6 and <= 20,
        BountyTier.Silver => minLevel is >= 12 and <= 30,
        BountyTier.Gold => minLevel >= 18,
        BountyTier.Platinum => minLevel >= 24,
        BountyTier.Mythril or BountyTier.Mythic or _ => false,
    };

    private static void RequireTargets(ImmutableArray<ushort> targets, string name)
    {
        if (targets.IsDefaultOrEmpty)
        {
            throw new ArgumentException("A pool of bounty targets must not be empty.", name);
        }
    }

    private static ImmutableArray<ushort> Filled(HashSet<ushort> found, ImmutableArray<ushort> otherwise)
    {
        if (found.Count == 0)
        {
            return otherwise;
        }

        ushort[] sorted = new ushort[found.Count];
        found.CopyTo(sorted);
        Array.Sort(sorted);
        return [.. sorted];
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

    private static bool LivesDeep(IReadOnlyList<BiomeKind> biomes)
    {
        for (int i = 0; i < biomes.Count; i++)
        {
            if (BiomeLand.IsDeep(biomes[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LivesUnderground(IReadOnlyList<BiomeKind> biomes)
    {
        for (int i = 0; i < biomes.Count; i++)
        {
            if (BiomeLand.IsUnderground(biomes[i]))
            {
                return true;
            }
        }

        return false;
    }
}
