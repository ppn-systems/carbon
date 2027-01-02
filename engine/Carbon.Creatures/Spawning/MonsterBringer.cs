// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Brings one monster into the world where the placer chose: its level by the distance from the origin, its elite
/// variant, rank and affixes, and what it owes the areas and counts against the world's total.
/// </summary>
internal sealed class MonsterBringer
{
    private readonly MonsterCatalog _catalog;
    private readonly SpawningConfig _config;
    private readonly MonsterScaling _scaling;
    private readonly Vector2 _worldOrigin;
    private readonly SpawnBudgets _budgets;
    private readonly WanderingMonsters _monsters;

    /// <summary>Initializes a new instance of the <see cref="MonsterBringer"/> class.</summary>
    public MonsterBringer(
        MonsterCatalog catalog,
        SpawningConfig config,
        MonsterScaling scaling,
        Vector2 worldOrigin,
        SpawnBudgets budgets,
        WanderingMonsters monsters)
    {
        _catalog = catalog;
        _config = config;
        _scaling = scaling;
        _worldOrigin = worldOrigin;
        _budgets = budgets;
        _monsters = monsters;
    }

    /// <summary>Gets whether the world's total leaves room for one more.</summary>
    public bool HasWorldRoom => _config.WorldBudget <= 0 || _monsters.Count < _config.WorldBudget;

    /// <summary>Gets whether one that lies under the lava is already within <paramref name="distance"/>.</summary>
    public bool HasLurkerWithin(Vector2 position, float distance) => _monsters.HasLurkerWithin(position, distance);

    /// <summary>Gets the level of a monster at <paramref name="position"/>, and its distance from the world's origin.</summary>
    public int LevelAt(Vector2 position, out float originDistance)
    {
        originDistance = Vector2.Distance(position, _worldOrigin);
        return _scaling.LevelAt(originDistance, out _);
    }

    /// <summary>Rolls whether the elite variant of a species comes in its place.</summary>
    public ushort ResolveEliteVariant(ushort baseIndex, int level, in SpawnConditions now, ref DeterministicRandom rng)
    {
        float eliteChance = !now.IsNight
            ? _config.DayEliteChance
            : now.IsBloodMoon
                ? MathF.Max(_config.Night.EliteChance, _config.BloodMoon.EliteChance)
                : _config.Night.EliteChance;
        if (rng.NextFloat() < eliteChance &&
            _catalog.TryGetEliteVariant(baseIndex, out ushort eliteIndex) &&
            _catalog.GetDefinition(eliteIndex).IsSpawnableAt(level))
        {
            return eliteIndex;
        }

        return baseIndex;
    }

    /// <summary>
    /// Creates the <paramref name="picked"/> monster, charges the areas around it and counts it as a wandering one.
    /// </summary>
    public Entity Create(
        WorldSimulation world,
        Span<ScanAnchor> anchors,
        in PickedMonster picked,
        in SpawnConditions now,
        ref DeterministicRandom rng)
    {
        (Vector2 position, ushort monsterIndex, float originDistance, bool nightOnly, bool isSeen) = picked;
        MonsterDefinition pickedDef = _catalog.GetDefinition(monsterIndex);
        MonsterRanksConfig ranks = _config.Ranks;
        MonsterRank rolledRank = MonsterRankPolicy.RollRank(ranks, pickedDef.IsBoss, pickedDef.IsElite, originDistance, now.IsNight, rng.NextFloat());
        byte affixMask = MonsterRankPolicy.RollAffixes(ranks, rolledRank, ref rng);
        MonsterTraits traits = pickedDef.RareProc is { SpawnChance: > 0f } rareProc && rng.NextFloat() < rareProc.SpawnChance
            ? MonsterTraits.RareProc
            : MonsterTraits.None;
        ScaledMonsterStats baseStats = _scaling.Compute(originDistance, now.IsNight, pickedDef, now.IsBloodMoon);
        ScaledMonsterStats rankedStats = MonsterRankPolicy.ApplyRank(ranks, in baseStats, rolledRank);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyAffixes(ranks, in rankedStats, affixMask);
        MonsterBirth birth = new(monsterIndex, position, stats, _config.MonsterLayer, _config.TargetLayerMask)
        {
            Rank = rolledRank,
            AffixMask = affixMask,
            Traits = traits,
            IsSeen = isSeen,
        };
        Entity monster = MonsterFactory.Spawn(world, _catalog, in birth);

        _budgets.Pay(anchors, position);
        _monsters.Add(world, anchors, monster, pickedDef, position, nightOnly, now.Sight);
        return monster;
    }
}
