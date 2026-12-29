// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>Brings one summoned monster into the world. Call under the world lock.</summary>
internal sealed class SummonedMonsters(
    WorldSimulation simulation,
    MonsterCatalog catalog,
    CreatureSystems creatures,
    GameplayEntropy entropy,
    IWorldClock clock,
    bool isArenaWorld,
    float tileSize)
{
    /// <summary>Spawns the <paramref name="number"/>th minion of a cry and sends it after its caller's quarry.</summary>
    public void Spawn(Entity caller, int number, ushort monsterIndex, Vector2 position, in ScaledMonsterStats stats)
    {
        MonsterDefinition definition = catalog.GetDefinition(monsterIndex);
        MonsterTraits traits = MonsterTraits.Summoned;
        if (definition.RareProc is { SpawnChance: > 0f } rareProc)
        {
            double roll = entropy.KeyAt(clock.CurrentTick).Sample(
                GameplayDomain.Spawn,
                clock.CurrentTick,
                (ulong)caller.Id,
                (uint)number);
            if (roll < rareProc.SpawnChance)
            {
                traits |= MonsterTraits.RareProc;
            }
        }

        MonsterBirth birth = new(monsterIndex, position, stats, WorldLayers.Monster, WorldLayers.Player)
        {
            Rank = MonsterRank.Normal,
            Traits = traits,
            IsSeen = true,
        };
        Entity minion = MonsterFactory.Spawn(simulation, catalog, in birth);
        if (isArenaWorld)
        {
            // Swept with its arena, not by the spawner of the open world.
            ArenaMonsters.WidenReach(simulation, minion, tileSize);
        }
        else
        {
            creatures.Spawner.TrackCalled(minion);
        }

        Entity quarry = simulation.Entities.TryGetComponent(caller, out AiBrainComponent callerBrain) &&
            simulation.Entities.IsAlive(callerBrain.TargetEntity)
                ? callerBrain.TargetEntity
                : Entity.Null;
        FightJoining.Join(simulation.Entities, minion, quarry);
    }
}
