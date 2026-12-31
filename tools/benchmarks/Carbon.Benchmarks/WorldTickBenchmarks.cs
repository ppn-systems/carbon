// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.AI.Systems;
using Carbon.Combat.Attacks;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Benchmarks;

/// <summary>
/// One engine tick of a populated world: players spread apart or together, the monsters spawned around them, AI,
/// movement, world collision and entity collision. Replication and the other server systems are not part of it.
/// </summary>
[MemoryDiagnoser]
public class WorldTickBenchmarks
{
    private const int TickRate = 30;
    private const float TileSize = 32f;
    private const float PlayerRadius = 7f;
    private const uint PlayerLayer = 1U;
    private const int WarmupTicks = 600;

    private WorldSimulation _world = null!;
    private CreatureSystems _creatures = null!;
    private ulong _tick;

    /// <summary>Number of players.</summary>
    [Params(1, 50, 200)]
    public int Players { get; set; }

    /// <summary>Whether the players are 3,072 units apart, or 32.</summary>
    [Params(true, false)]
    public bool Spread { get; set; }

    /// <summary>Creates the world, places the players and ticks until the monsters are there.</summary>
    [GlobalSetup]
    public void Setup()
    {
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(12345UL));
        _world = new WorldSimulation(TickRate, TileSize) { WorldPhysics = chunks.Physics };
        CreatureContent content = CreatureContent.LoadDefault();
        CreatureSystems creatures = CreatureSystems.Register(
            _world,
            content.Catalog,
            content.Spawning,
            new SpawnGround(new ChunkWorldSpawnSurface(
                chunks,
                content.Spawning.VillageSafeMarginTiles,
                content.Spawning.Dungeon?.ExitSafeMarginTiles ?? 8), chunks.SpawnWorldPosition),
            new FixedEntropy(),
            new CreatureHooks(new NoEffects(), Ai: body => new AiBehaviorSystem(body, chunks.NavGrid, TileSize, content.Spawning.MonsterLayer)));

        int columns = this.Spread ? 15 : 10;
        float spacing = this.Spread ? 3072f : 32f;
        for (int i = 0; i < this.Players; i++)
        {
            Vector2 position = chunks.SpawnWorldPosition + (new Vector2(i % columns, i / columns) * spacing);
            chunks.UpdateAroundPosition(position, chunkRadius: 2, evictionRadius: 8, stream: (ulong)i + 1UL);
            Entity player = _world.SpawnNetworkEntity((ulong)i + 1UL, position, PlayerRadius);
            _world.Entities.SetCollider(player, SwimmingColliders.AsSwimmer(new Collider2D(ColliderKind.Circle, PlayerRadius, false, PlayerLayer, uint.MaxValue)));
            _world.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
            _world.Entities.SetHealth(player, new HealthComponent(100f, 100f));
            _world.Entities.SetComponent(player, default(SpawnAnchorComponent));
        }

        _creatures = creatures;
        creatures.Spawner.RequestScan();
        for (int i = 0; i < WarmupTicks; i++)
        {
            this.Tick();
        }

        if (creatures.Spawner.LiveMonsterCount == 0)
        {
            throw new InvalidOperationException("No monsters spawned: the benchmark would measure an empty world.");
        }

        Console.WriteLine($"// {this.Players} players, spread={this.Spread}: {creatures.Spawner.LiveMonsterCount} monsters");
    }

    /// <summary>Runs one tick.</summary>
    [Benchmark]
    public void Tick()
    {
        _tick++;
        _world.Tick(new FixedTickArgs(_tick, 1f / TickRate, _tick / (double)TickRate));
        _world.Events.ClearAll();
        _world.ClearAllDirtyFlags();
    }

    /// <summary>Runs one scan of the monster spawner alone, half a second of game time after the last.</summary>
    [Benchmark]
    public void SpawnerScan()
    {
        _tick += 15;
        _creatures.Spawner.RequestScan();
        _creatures.Spawner.Update(_world, new FixedTickArgs(_tick, 1f / TickRate, _tick / (double)TickRate));
        _world.Events.ClearAll();
        _world.ClearAllDirtyFlags();
    }

    private sealed class FixedEntropy : IGameplayEntropy
    {
        private readonly GameplayKey _key = GameplayKey.FromBytes("carbon-benchmark"u8);

        public GameplayKey KeyAt(ulong tick) => _key;
    }

    private sealed class NoEffects : IAttackEffects
    {
        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage) => true;

        public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
        {
        }
    }
}
