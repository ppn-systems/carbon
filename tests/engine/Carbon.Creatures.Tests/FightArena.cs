// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Creatures.Systems;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Tests;

/// <summary>
/// A <see cref="FightGround"/> with the systems that make monsters fight, in their order: the AI, the monster brain, the
/// attacks and the knockback. Nothing is spawned but what a test asks for.
/// </summary>
internal sealed class FightArena
{
    private const float TickSeconds = 1f / 30f;

    private readonly SpawningConfig _spawning = CreatureTestData.LoadSpawning();
    private readonly MonsterScaling _scaling;

    public FightArena(int size = 64)
    {
        this.Ground = new FightGround(size);
        this.World = new WorldSimulation(tickRate: 30) { WorldPhysics = this.Ground };
        this.Catalog = CreatureTestData.LoadCatalog();
        this.Attacks = new AttackSystem(this.Catalog.AttackProfiles, new TestCreatureAttackEffects());
        this.World.RegisterSystem(new AiBehaviorSystem(new CreatureAiBody(this.Catalog), this.Ground, FightGround.Tile));
        this.Brain = new MonsterBrainSystem(this.Catalog, this.Attacks);
        this.World.RegisterSystem(this.Brain);
        this.World.RegisterSystem(this.Attacks);
        this.World.RegisterSystem(new KnockbackSystem(this.Catalog));
        _scaling = new MonsterSpawnerSystem(this.Catalog, _spawning, new FixedBiomeSampler(Maps.Biomes.BiomeKind.LushPlains), Vector2.Zero,
            Testing.TestGameplayKeys.Entropy(7UL)).Scaling;
    }

    public FightGround Ground { get; }

    public WorldSimulation World { get; }

    public MonsterCatalog Catalog { get; }

    public AttackSystem Attacks { get; }

    public MonsterBrainSystem Brain { get; }

    public ulong Tick { get; private set; }

    public static Vector2 At(float tileX, float tileY) => new((tileX + 0.5f) * FightGround.Tile, (tileY + 0.5f) * FightGround.Tile);

    public Entity SpawnMonster(string id, Vector2 position, MonsterRank? rank = null)
    {
        ushort index = this.Catalog.GetIndex(id);
        ScaledMonsterStats stats = _scaling.Compute(0f, isNight: false, this.Catalog.GetDefinition(index));
        Entity monster = MonsterFactory.Spawn(this.World, this.Catalog,
            new MonsterBirth(index, position, stats, _spawning.MonsterLayer, _spawning.TargetLayerMask) { Rank = rank });
        _ = this.World.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(monster, static () => new ThreatTable());
        return monster;
    }

    public uint MonsterLayer => _spawning.MonsterLayer;

    /// <summary>A monster born in sight, which arrives before it acts (ADR-134).</summary>
    public Entity SpawnArriving(string id, Vector2 position, MonsterRank? rank = null)
    {
        ushort index = this.Catalog.GetIndex(id);
        ScaledMonsterStats stats = _scaling.Compute(0f, isNight: false, this.Catalog.GetDefinition(index));
        MonsterBirth birth = new(index, position, stats, _spawning.MonsterLayer, _spawning.TargetLayerMask) { Rank = rank, IsSeen = true };
        Entity monster = MonsterFactory.Spawn(this.World, this.Catalog, in birth);
        _ = this.World.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(monster, static () => new ThreatTable());
        return monster;
    }

    public Vector2 Position(Entity entity) => this.World.Entities.GetTransform(entity).Position;

    public AiState State(Entity entity) => this.World.Entities.GetComponent<AiBrainComponent>(entity).State;

    public void TakeNote(Entity monster, Entity target) => this.World.Entities.SetComponent(monster,
        this.World.Entities.GetComponent<AiBrainComponent>(monster).Targeting(target));

    public Entity SpawnPlayer(Vector2 position, float health = 1e9f)
    {
        Entity player = this.World.SpawnEntity(position, radius: 6f);
        this.World.Entities.SetCollider(player, Collider2D.CreateCircle(6f) with { Layer = _spawning.TargetLayerMask });
        this.World.Entities.SetHealth(player, new HealthComponent(health, health));
        this.World.Entities.SetVelocity(player, new Velocity2D(Vector2.Zero));
        return player;
    }

    /// <summary>Puts the monster in the middle of a fight with <paramref name="target"/>.</summary>
    public void Engage(Entity monster, Entity target) => this.World.Entities.SetComponent(monster,
        this.World.Entities.GetComponent<AiBrainComponent>(monster) with { State = AiState.Attack, TargetEntity = target });

    /// <summary>The monster brain alone, once: nothing thinks before it and nothing moves after it.</summary>
    public void Decide() => this.Brain.Update(this.World, new FixedTickArgs(this.Tick, TickSeconds, this.Tick * (double)TickSeconds));

    public void Step()
    {
        this.World.Events.ClearAll();
        this.World.Tick(new FixedTickArgs(this.Tick, TickSeconds, this.Tick * (double)TickSeconds));
        this.Tick++;
    }
}
