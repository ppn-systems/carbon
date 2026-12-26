// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;

namespace Carbon.Creatures.Tests;

/// <summary>
/// A painted lake in chunk (0, 0), rows 4..12: land at x &lt;= 5, then Shore (6), Shallow (7), Medium (8), Deep
/// (9, 10) and Abyss (11, 12), then land. Creatures run the real AI, brain and movement against it.
/// </summary>
internal sealed class LakeArena
{
    public const double TickSeconds = 1.0 / 30.0;
    public const float Tile = 32f;
    public const int Row = 8;

    private readonly SpawningConfig _config = CreatureTestData.LoadSpawning();
    private readonly CreatureSystems _systems;
    private ulong _tick;

    public static Vector2 Centre(int tx) => At(tx, Row);

    public static Vector2 At(float tileX, float tileY) => new((tileX + 0.5f) * Tile, (tileY + 0.5f) * Tile);

    public LakeArena()
    {
        this.Map = CreateLake();
        this.World = new WorldSimulation(tickRate: 30) { WorldPhysics = this.Map.Physics };
        _systems = CreatureSystems.Register(
            this.World,
            this.Catalog,
            _config,
            new FixedBiomeSampler(BiomeKind.LushPlains),
            new Vector2(-1_000_000f, 0f),
            entropy: TestGameplayKeys.Entropy(5UL),
            effects: new TestCreatureAttackEffects(),
            ai: body => new AiBehaviorSystem(body, this.Map.NavGrid, Tile));
    }

    public MonsterCatalog Catalog { get; } = CreatureTestData.LoadCatalog();

    public ChunkWorld2D Map { get; }

    public WorldSimulation World { get; }

    public Entity SpawnPlayer(Vector2 position)
    {
        Entity player = this.World.SpawnEntity(position, radius: 6f);
        this.World.Entities.SetCollider(player, Collider2D.CreateCircle(6f) with { Layer = _config.TargetLayerMask });
        this.World.Entities.SetHealth(player, new HealthComponent(1_000_000f, 1_000_000f));
        return player;
    }

    public Entity SpawnMonster(string id, Vector2 position)
    {
        ushort index = this.Catalog.GetIndex(id);
        ScaledMonsterStats stats = _systems.Spawner.Scaling.Compute(0f, isNight: false, this.Catalog.GetDefinition(index));
        return MonsterFactory.Spawn(this.World, this.Catalog, new MonsterBirth(index, position, stats, _config.MonsterLayer, _config.TargetLayerMask));
    }

    /// <summary>Moves the clock on without stepping the world, so a fight starts on another side of a strafe.</summary>
    public void SkipTo(ulong tick) => _tick = tick;

    public void StepTick()
    {
        this.World.Events.ClearAll();
        this.World.Tick(new FixedTickArgs(_tick, (float)TickSeconds, _tick * TickSeconds));
        _tick++;
    }

    public Vector2 Position(Entity entity) => this.World.Entities.GetTransform(entity).Position;

    public float Distance(Entity a, Entity b) => Vector2.Distance(this.Position(a), this.Position(b));

    private static ChunkWorld2D CreateLake()
    {
        (int X, float Depth)[] columns = [(6, 0.010f), (7, 0.030f), (8, 0.070f), (9, 0.150f), (10, 0.150f), (11, 0.250f), (12, 0.250f)];
        ChunkWorld2D world = new(new ProceduralWorldGenerator(99UL), tileSize: Tile);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);
        _ = chunk.Props.RemoveAll(static _ => true);
        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                chunk.SetTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: false, Variant: 0));
            }
        }

        for (int y = 4; y <= 12; y++)
        {
            foreach ((int x, float depth) in columns)
            {
                BiomeKind biome = WaterDepth.BiomeFor(WaterDepth.TierOf(depth));
                chunk.SetTile(x, y, new MapTile(biome, WaterDepth.ToElevation(depth), 0.5f, 0.85f, BiomeProperties.Get(biome).IsSolid, Variant: 0));
            }
        }

        return world;
    }
}
