// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Creatures.Components;
using Carbon.Creatures.Events;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Creatures.Systems;
using Carbon.Maps.Biomes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;

namespace Carbon.Creatures.Tests;

/// <summary>A world that runs the monster spawner alone, on a fixed clock, around players a test places.</summary>
internal sealed class SpawnRun
{
    public SpawnRun(
        ulong seed = 1UL,
        SpawningConfig? config = null,
        ISpawnSurface? surface = null,
        float hour = 12f)
    {
        this.Config = config ?? CreatureTestData.LoadSpawning();
        this.Spawner = new MonsterSpawnerSystem(
            CreatureTestData.LoadCatalog(),
            this.Config,
            surface ?? new FixedBiomeSampler(BiomeKind.LushPlains),
            Vector2.Zero,
            TestGameplayKeys.Entropy(seed))
        {
            TimeOfDayHours = hour,
        };
        this.World.RegisterSystem(this.Spawner);
    }

    /// <summary>Far enough from the origin for every species of the heartland and frontier to live there.</summary>
    public static Vector2 Frontier { get; } = new(20_000f, 0f);

    public SpawningConfig Config { get; }

    public WorldSimulation World { get; } = new(tickRate: 30);

    public MonsterSpawnerSystem Spawner { get; }

    public List<MonsterSpawnedEvent> Spawns { get; } = [];

    // A player is not on the monsters' target layer, so monsters stay where they appear.
    public Entity AddPlayer(Vector2 position)
    {
        Entity player = this.World.SpawnEntity(position, radius: 6f);
        this.World.Entities.SetComponent(player, default(SpawnAnchorComponent));
        this.Spawner.RequestScan();
        return player;
    }

    public void Move(Entity entity, Vector2 position) =>
        this.World.Entities.SetTransform(entity, new Transform2D(position));

    public void Step(int ticks = 1)
    {
        for (int i = 0; i < ticks; i++)
        {
            _ = this.World.Update(1.0 / 30.0);
            foreach (MonsterSpawnedEvent spawn in this.World.Events.Read<MonsterSpawnedEvent>())
            {
                this.Spawns.Add(spawn);
            }

            this.World.Events.ClearAll();
        }
    }

    public List<Entity> Monsters()
    {
        List<Entity> monsters = [];
        ComponentPool<MonsterComponent> pool = this.World.Entities.GetPool<MonsterComponent>();
        for (int i = 0; i < pool.EntitySlots.Length; i++)
        {
            monsters.Add(this.World.Entities.GetEntity(pool.EntitySlots[i]));
        }

        return monsters;
    }

    public Vector2 PositionOf(Entity entity) => this.World.Entities.GetTransform(entity).Position;

    public int CountWithin(Vector2 centre, float radius)
    {
        int count = 0;
        foreach (Entity monster in this.Monsters())
        {
            if (Vector2.Distance(this.PositionOf(monster), centre) <= radius)
            {
                count++;
            }
        }

        return count;
    }

    public void Kill(Entity monster) => this.World.DespawnEntity(monster);

    public static bool InView(Vector2 monster, Vector2 player, float half = 832f) =>
        MathF.Abs(monster.X - player.X) <= half && MathF.Abs(monster.Y - player.Y) <= half;
}
