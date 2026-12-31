// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Grounds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Brings a wave of a raid into the world (ADR-096 D2): who comes, where on the ring, and marching on the post. One
/// random stream per post and tick. Call under the world lock.
/// </summary>
internal sealed class RaidWaves(
    WorldSimulation simulation, ChunkWorld2D chunkWorld, CreatureSystems creatures, MonsterCatalog catalog, GameplayEntropy entropy,
    IWorldClock clock, float tileSize)
{
    private readonly Func<int, int, bool> _isOpen = (x, y) =>
        chunkWorld.NavGrid.IsWalkable(x, y) && !chunkWorld.Buildings.TryGetStructure(x, y, out _);

    /// <summary>Spawns the wave the battle's clock stands at.</summary>
    public void Spawn(DefenceBattle battle)
    {
        DefenceRules rules = battle.Clock.Rules;
        int size = battle.Clock.WaveSize;
        Vector2 post = this.Centre(battle.PostX, battle.PostY);
        ulong stream = (ulong)TileKey.Pack(battle.PostX, battle.PostY);
        DeterministicRandom random = entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.Defence, clock.CurrentTick, stream);
        for (int i = 0; i < size; i++)
        {
            bool isElite = WaveRoster.IsElite(battle.Clock, i);
            string id = WaveRoster.Pick(rules, isElite, ref random);
            if (!catalog.TryGetIndex(id, out ushort index))
            {
                continue;
            }

            MonsterDefinition definition = catalog.GetDefinition(index);
            ScaledMonsterStats stats = creatures.Spawner.Scaling.ComputeAtLevel(battle.Level, 0, isNight: false, definition);
            (int x, int y) = SpawnRing.Pick(rules, battle.PostX, battle.PostY, ref random, _isOpen);
            MonsterBirth birth = new(index, this.Centre(x, y), stats, WorldLayers.Monster, WorldLayers.Player)
            {
                Rank = isElite ? MonsterRank.Elite : MonsterRank.Normal,
            };
            Entity monster = MonsterFactory.Spawn(simulation, catalog, in birth);

            // They walk on the post, fight who stands in the way, and never give up or run.
            AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(monster);
            simulation.Entities.SetComponent(monster, brain.MarchingTo(post, rules.SpawnMaxTiles * 2 * tileSize));
            AiTacticsComponent tactics = simulation.Entities.GetComponent<AiTacticsComponent>(monster);
            simulation.Entities.SetComponent(monster, tactics with { FleeHealthFraction = 0f, GiveUpTicks = 0 });
            battle.Monsters.Add(monster);
        }
    }

    private Vector2 Centre(int tileX, int tileY) => TileSpace.Middle(tileX, tileY, tileSize);
}
