// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>Raises the guards around a dug up treasure (ADR-088 D2).</summary>
internal sealed class GuardRaising(
    WorldSimulation simulation,
    CreatureSystems creatures,
    MonsterCatalog catalog,
    TreasureRolls rolls,
    TreasureGuards guards,
    HuntingGround ground)
{
    /// <summary>
    /// <see langword="false"/>, with no guard left behind, when too few could be raised: an unguarded treasure is never paid.
    /// </summary>
    public bool TryRaiseLocked(TreasureTable table, PlayerState state, TreasureHunt hunt)
    {
        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        int wanted = random.NextInt(table.Settings.MinGuards, table.Settings.MaxGuards + 1);
        Vector2 centre = ground.CentreOf(hunt.Record.TileX, hunt.Record.TileY);
        for (int attempt = 0; attempt < 96 && hunt.Guards.Count < wanted; attempt++)
        {
            float angle = random.NextFloat() * MathF.Tau;
            float radius = (2f + (attempt / 12) + random.NextFloat()) * ground.TileSize;
            Vector2 position = centre + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            if (creatures.Spawner.TryPickForGroup(position, random.NextFloat(), out ushort index, out float distance))
            {
                this.SpawnLocked(hunt, index, position, distance);
            }
        }

        // Too little open ground around: the rest rise on the treasure itself.
        while (hunt.Guards.Count < table.Settings.MinGuards &&
            creatures.Spawner.TryPickAnySpecies(centre, random.NextFloat(), out ushort index, out float distance))
        {
            this.SpawnLocked(hunt, index, centre, distance);
        }

        if (hunt.Guards.Count < table.Settings.MinGuards)
        {
            guards.DespawnLocked(hunt);
            return false;
        }

        hunt.IsGuarded = true;
        hunt.AwaySinceTick = 0UL;
        return true;
    }

    private void SpawnLocked(TreasureHunt hunt, ushort index, Vector2 position, float originDistance)
    {
        MonsterDefinition definition = catalog.GetDefinition(index);
        ScaledMonsterStats stats = creatures.Spawner.Scaling.Compute(originDistance, creatures.Spawner.IsNight, definition);
        MonsterBirth birth = new(index, position, stats, WorldLayers.Monster, WorldLayers.Player) { Rank = MonsterRank.Normal, IsSeen = true };
        guards.AddLocked(hunt, MonsterFactory.Spawn(simulation, catalog, in birth));
    }
}
