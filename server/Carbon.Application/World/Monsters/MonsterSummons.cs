// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Combat.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>The companions an attack calls: how many, of what kind and where. Call under the world lock.</summary>
internal sealed class MonsterSummons(
    WorldSimulation simulation,
    MonsterCatalog catalog,
    SpawnedMonsterRules rules,
    SummonPlaces places,
    SummonStats stats,
    SummonedMonsters minions)
{
    private readonly Entity[] _standing = new Entity[32];

    /// <summary>
    /// Calls the companions of a cry. <see langword="false"/> when as many monsters stand near as may, and then the cry
    /// does nothing else either.
    /// </summary>
    public bool Answer(in AttackUtilityEvent cry)
    {
        if (cry.SummonCount <= 0 || !rules.MayCallHelp(cry.Attacker) ||
            !catalog.TryGetAttackProfileDefinition(cry.ProfileId, out AttackProfileDefinition? profile) ||
            profile is null ||
            string.IsNullOrEmpty(profile.SummonMonsterId) ||
            !catalog.TryGetIndex(profile.SummonMonsterId, out ushort summonIndex))
        {
            return true;
        }

        Vector2 center = simulation.Entities.GetTransform(cry.Attacker).Position;
        simulation.Overlaps.Circle(center, 260f, _standing, out int nearbyMobs, WorldLayers.Monster);
        int toSpawn = Math.Min(cry.SummonCount, Math.Max(0, SummonRules.MostStanding - nearbyMobs));
        if (toSpawn <= 0)
        {
            return false;
        }

        MonsterDefinition summoned = catalog.GetDefinition(summonIndex);
        ScaledMonsterStats summonStats = stats.Of(cry.Attacker, summoned, center);
        uint terrain = MonsterFactory.TerrainMaskOf(summoned);
        for (int s = 0; s < toSpawn; s++)
        {
            float angle = s / (float)toSpawn * MathF.Tau;
            Vector2 wanted = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 46f);
            if (places.TryPlace(center, wanted, terrain, out Vector2 place))
            {
                minions.Spawn(cry.Attacker, s, summonIndex, place, in summonStats);
            }
        }

        return true;
    }
}
