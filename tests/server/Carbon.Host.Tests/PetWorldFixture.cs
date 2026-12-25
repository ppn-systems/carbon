// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Creatures.Components;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Pets;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>A real world with one tamer and the monsters a test places, for the pet tests.</summary>
internal sealed class PetWorldFixture
{
    public const ulong Conn = 91UL;
    public const ulong Other = 92UL;
    public const int TickRate = 30;

    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
    private readonly CreatureContent _creatures;
    private readonly CountingObserver _observer = new();
    private CharacterRecord _record;

    public PetWorldFixture(string? tameChance = null, string? tameChancePerMiss = null, string generator = "procedural")
    {
        static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));
        this.Economy = GameEconomy.Load(
            Read("items.json"), Read("recipes.json"), Read("economy.json"), Read("crafting_fees.json"), Read("loot.json"), Read("enhancement.json"), Read("repair.json"));
        _creatures = TestCreatures.WithoutWanderers(); // only the monsters a test places
        string pets = Read(PetRules.FileName);
        if (tameChance is not null)
        {
            pets = pets.Replace("\"tameChance\": 0.35", $"\"tameChance\": {tameChance}", StringComparison.Ordinal);
        }

        if (tameChancePerMiss is not null)
        {
            pets = pets.Replace("\"tameChancePerMiss\": 0.15", $"\"tameChancePerMiss\": {tameChancePerMiss}", StringComparison.Ordinal);
        }

        _creatures = _creatures with { Pets = PetRules.LoadFromJson(pets, _creatures.Catalog) };
        this.Time = new AdjustableTime();
        this.Sink = new RecordingOutboundSink();
        this.World = TestWorld.Create(this.Sink, d => d with
        {
            TickRate = TickRate,
            GeneratorKind = generator,
            Economy = this.Economy,
            Creatures = _creatures,
            Entropy = TestGameplayEntropy.Create(104UL),
            Time = this.Time,
            LifecycleObserver = _observer,
        });

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(_creatures.Pets.Settings.TreatItem, 10));
        Vector2 spawn = this.World.DefaultSpawnWorldPosition;
        _record = new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Tamer", Power: 100UL, Look: default, PositionX: spawn.X, PositionY: spawn.Y,
            CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag),
            UpdatedAtUtc: DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
        this.World.TryEnterWorld(Conn, _record).Status.Should().Be(OpStatus.Ok);
        this.Step(1);
        this.Hero.IsGodMode = true;
    }

    public AuthoritativeWorld World { get; }

    public GameEconomy Economy { get; }

    public AdjustableTime Time { get; }

    public RecordingOutboundSink Sink { get; }

    public List<Entity> Spawned { get; } = [];

    public int Kills => _observer.Kills;

    public List<string?> KilledIds => _observer.Ids;

    public PlayerState Hero => this.Player(Conn);

    public ulong HeroNetworkId => this.Hero.Session.PlayerNetworkId;

    public int Treats => this.Hero.Inventory.CountItem(_creatures.Pets!.Settings.TreatItem);

    public int StatusCount => this.Sink.PetStatuses.Count(s => s.ConnectionId == Conn);

    public PetStatusSnapshot LastStatus => this.Sink.PetStatuses.Last(s => s.ConnectionId == Conn).Status;

    public PlayerState Player(ulong connection)
    {
        this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    public Vector2 Position(Entity entity) => this.World.Simulation.Entities.GetTransform(entity).Position;

    public ulong NetworkId(Entity entity) => this.World.Simulation.Entities.GetComponent<NetworkIdentity>(entity).NetworkId;

    public PetRecord GivePet(ushort species = 101, byte level = 1)
    {
        this.Hero.Pets.TryAdd(species).Should().BeTrue();
        this.Hero.Pets.TryChoose(this.Hero.Pets.Count - 1).Should().BeTrue();
        PetRecord pet = this.Hero.Pets.Active!;
        WorldProbe.SetPet(pet, level: level);
        this.Step(1);
        return pet;
    }

    public void RecomputeHero() =>
        this.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);

    public Entity SpawnMonster(
        string id,
        float health,
        float tiles = 1f,
        MonsterRank rank = MonsterRank.Normal,
        float maxHealth = 100f,
        MonsterTraits traits = MonsterTraits.None,
        bool foughtByHero = true)
    {
        ushort index = _creatures.Catalog.GetIndex(id);
        Vector2 at = this.Position(this.Hero.Entity) + new Vector2(tiles * 32f, 0f);
        ScaledMonsterStats stats = new MonsterScaling(_creatures.Spawning).Compute(0f, false, _creatures.Catalog.GetDefinition(index));
        Entity monster = MonsterFactory.Spawn(
            this.World.Simulation, _creatures.Catalog, index, at, in stats,
            _creatures.Spawning.MonsterLayer, _creatures.Spawning.TargetLayerMask, rankOverride: rank, traits: traits);
        this.Step(1);

        // It stands still and harmless to the owner, so only the test decides what happens to it.
        this.World.Simulation.Entities.SetComponent(
            monster,
            this.World.Simulation.Entities.GetComponent<AiBrainComponent>(monster) with { AggroRadius = 0f, MoveSpeed = 0f, PatrolRadius = 0f, State = AiState.Idle });
        this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(maxHealth * health, maxHealth));
        this.World.Simulation.Entities.SetTransform(monster, new Transform2D(at));
        this.Spawned.Add(monster);
        if (foughtByHero)
        {
            this.Damage(Conn, monster, 10f);
        }

        return monster;
    }

    // What a blow records for taming, without the blow.
    public void Damage(ulong connection, Entity monster, float amount) =>
        WorldProbe.NoteTameDamage(this.World, this.Player(connection), this.NetworkId(monster), amount);

    public void Attack(byte hotbarSlot = 0)
    {
        Vector2 aim = this.Position(this.Hero.Entity) + new Vector2(32f, 0f);
        this.World.EnqueueAttackInput(Conn, 0UL, aim, hotbarSlot).Should().Be(OpStatus.Ok);
        this.Step(1);
    }

    public void UseTreat()
    {
        this.Step(2 * TickRate);
        this.Attack();
    }

    public void EnterOther()
    {
        Vector2 at = this.Position(this.Hero.Entity) + new Vector2(40f, 0f);
        CharacterRecord other = _record with { Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), Name = "Rival", PositionX = at.X, PositionY = at.Y };
        this.World.TryEnterWorld(Other, other).Status.Should().Be(OpStatus.Ok);
        this.Step(1);
    }

    public void MoveHero(Vector2 to) =>
        this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(to));

    public void MoveHeroToDeepWater()
    {
        int originX = (int)(this.World.DefaultSpawnWorldPosition.X / 32f);
        int originY = (int)(this.World.DefaultSpawnWorldPosition.Y / 32f);
        for (int radius = 16; radius < 1600; radius += 8)
        {
            for (int step = 0; step < 64; step++)
            {
                float angle = step / 64f * MathF.Tau;
                int x = originX + (int)(MathF.Cos(angle) * radius);
                int y = originY + (int)(MathF.Sin(angle) * radius);
                if (this.World.Chunks.GetTileAtWorld(x, y).Biome == BiomeKind.DeepOcean)
                {
                    this.MoveHero(new Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f));
                    return;
                }
            }
        }

        throw new InvalidOperationException("no deep water found");
    }

    public CharacterRecord Relog()
    {
        this.World.TrySnapshotAndLeaveForTransfer(Conn, out CharacterRecord? saved, out _, out _).Should().BeTrue();
        _record = saved!;
        this.World.TryEnterWorld(Conn, _record).Status.Should().Be(OpStatus.Ok);
        this.Step(1);
        this.Hero.IsGodMode = true;
        return saved!;
    }

    public sealed class AdjustableTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L);

        public override DateTimeOffset GetUtcNow() => this.Now;
    }

    private sealed class CountingObserver : IWorldLifecycleObserver
    {
        public int Kills { get; private set; }

        public List<string?> Ids { get; } = [];

        public void OnWorldEvent(in WorldLifecycleEvent worldEvent)
        {
            if (worldEvent.Kind == WorldLifecycleEventKind.MonsterKilled)
            {
                this.Kills++;
                this.Ids.Add(worldEvent.MonsterId);
            }
        }
    }
}
