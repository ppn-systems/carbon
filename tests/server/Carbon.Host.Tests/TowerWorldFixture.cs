// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RecordingOutboundSink = Carbon.Host.Tests.AuthoritativeWorldMultiplayerTests.RecordingOutboundSink;

namespace Carbon.Host.Tests;

/// <summary>
/// Skyhaven and the tower behind a <see cref="WorldDirectory"/>, with short floor times so a run fits a test. Waves are
/// cleared by removing the monsters; the tests about rewards use real combat.
/// </summary>
internal sealed class TowerWorldFixture : IDisposable
{
    public const int FloorSeconds = 30;
    public const int BreakSeconds = 1;
    public const int ReconnectSeconds = 3;
    public const int TickRate = 30;

    private static readonly Lazy<GameEconomy> s_economy = new(LoadShortTimedEconomy);

    private ulong _nextConnection = 500UL;

    public TowerWorldFixture(ITowerStore? store = null)
    {
        this.Store = store ?? new InMemoryTowerStore();
        this.Sink = new RecordingOutboundSink();
        this.Directory = this.CreateDirectory();
        this.Directory.TryGetWorld("tower", out AuthoritativeWorld? tower).Should().BeTrue();
        this.Directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town).Should().BeTrue();
        this.Tower = tower!;
        this.Town = town!;
    }

    public static GameEconomy Economy => s_economy.Value;

    public ITowerStore Store { get; }

    public FixedTime Time { get; } = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    public RecordingOutboundSink Sink { get; }

    public WorldDirectory Directory { get; private set; }

    public AuthoritativeWorld Tower { get; private set; }

    public AuthoritativeWorld Town { get; private set; }

    /// <summary>A new process over the same store: what a server restart leaves behind.</summary>
    public void Restart()
    {
        this.Directory = this.CreateDirectory();
        _ = this.Directory.TryGetWorld("tower", out AuthoritativeWorld? tower);
        _ = this.Directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town);
        this.Tower = tower!;
        this.Town = town!;
    }

    /// <summary>A character standing next to the Tower Keeper in Skyhaven.</summary>
    public Climber Join(string name = "Climber", CharacterQuest quest = default)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(bag);
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            Power: 500UL,
            Look: default,
            PositionX: -7.5f * 32f,
            PositionY: -4.5f * 32f,
            CurrentHealth: 100f,
            MaxHealth: 100f,
            SelectedHotbarSlot: 2,
            InventoryBlob: InventoryBinaryCodec.Serialize(bag),
            UpdatedAtUtc: DateTimeOffset.UtcNow,
            WorldId: "skyhaven",
            Quest: quest);
        ulong connection = ++_nextConnection;
        this.Directory.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        this.Town.StepFixedTick();
        return new Climber(connection, record);
    }

    public ulong KeeperNetworkId
    {
        get
        {
            foreach (KeyValuePair<ulong, NpcActorProfile> actor in Actors(this.Town))
            {
                if (actor.Value.Kind == EntityKind.Npc && actor.Value.ArchetypeId == WorldActorCatalog.TowerKeeper)
                {
                    return actor.Key;
                }
            }

            return 0UL;
        }
    }

    public async Task<TowerStatusSnapshot> SendAsync(Climber climber, TowerAction action, int floor = 0) =>
        await this.Directory.SubmitTowerCommandAsync(climber.Connection, action, this.KeeperNetworkId, (byte)floor).ConfigureAwait(false);

    /// <summary>Claims a milestone and runs the tick that pays it.</summary>
    public async Task<TowerStatusSnapshot> ClaimAsync(Climber climber, int floor)
    {
        Task<TowerStatusSnapshot> claim = this.SendAsync(climber, TowerAction.Claim, floor);
        this.Town.StepFixedTick();
        return await claim.ConfigureAwait(false);
    }

    /// <summary>Enters at <paramref name="floor"/> and ticks until its wave stands.</summary>
    public async Task EnterAsync(Climber climber, int floor = 1)
    {
        TowerStatusSnapshot reply = await this.SendAsync(climber, TowerAction.Enter, floor).ConfigureAwait(false);
        reply.Error.Should().Be(TowerError.None);
        this.Step(1);
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Tower.StepFixedTick();
        }
    }

    /// <summary>Puts a player who is in Skyhaven at <paramref name="position"/>.</summary>
    public void MoveInTown(Climber climber, Vector2 position)
    {
        Entity entity = this.State(climber).Entity;
        WorldSimulation simulation = Simulation(this.Town);
        simulation.Entities.SetTransform(entity, simulation.Entities.GetTransform(entity) with { Position = position });
    }

    public AuthoritativeWorld WorldOf(Climber climber) => this.Directory.ResolveForConnection(climber.Connection);

    public TowerStatusSnapshot LastStatus(Climber climber) => this.Sink.TowerStatuses.Last(s => s.ConnectionId == climber.Connection).Status;

    /// <summary>The living monsters of the tower world.</summary>
    public List<(Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position)> Monsters()
    {
        WorldSimulation simulation = Simulation(this.Tower);
        List<(Entity, ulong, NpcActorProfile, Vector2)> monsters = [];
        foreach (KeyValuePair<ulong, NpcActorProfile> actor in Actors(this.Tower))
        {
            if (actor.Value.Kind == EntityKind.Monster && simulation.TryGetEntityByNetworkId(actor.Key, out Entity entity) && simulation.Entities.HasTransform(entity))
            {
                monsters.Add((entity, actor.Key, actor.Value, simulation.Entities.GetTransform(entity).Position));
            }
        }

        return monsters;
    }

    /// <summary>Removes the standing wave and ticks once so the floor counts as cleared.</summary>
    public void ClearWave()
    {
        WorldSimulation simulation = Simulation(this.Tower);
        foreach ((Entity entity, _, _, _) in this.Monsters())
        {
            simulation.DespawnEntity(entity);
        }

        this.Step(1);
    }

    /// <summary>Clears the current floor and waits out the rest, until the next wave stands.</summary>
    public void ClimbOneFloor()
    {
        this.ClearWave();
        this.Step((BreakSeconds * TickRate) + 1);
    }

    /// <summary>Leaves a monster one hit from death.</summary>
    public void Kill(Entity monster)
    {
        WorldSimulation simulation = Simulation(this.Tower);
        simulation.Entities.SetHealth(monster, new HealthComponent(0.01f, simulation.Entities.GetHealth(monster).Max));
    }

    public PlayerState State(Climber climber)
    {
        PlayerRegistry players = (PlayerRegistry)Field(this.WorldOf(climber), "_players");
        players.TryGetByConnection(climber.Connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public HealthComponent Health(Climber climber) => Simulation(this.WorldOf(climber)).Entities.GetHealth(this.State(climber).Entity);

    public void SetHealth(Climber climber, float current, float max) =>
        Simulation(this.WorldOf(climber)).Entities.SetHealth(this.State(climber).Entity, new HealthComponent(current, max));

    public Vector2 Position(Climber climber) => Simulation(this.WorldOf(climber)).Entities.GetTransform(this.State(climber).Entity).Position;

    public void Dispose()
    {
        // Worlds hold no unmanaged state; the fixture is disposable so tests can scope it.
    }

    private static object Field(AuthoritativeWorld world, string name) =>
        typeof(AuthoritativeWorld).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static WorldSimulation Simulation(AuthoritativeWorld world) => (WorldSimulation)Field(world, "_simulation");

    private static Dictionary<ulong, NpcActorProfile> Actors(AuthoritativeWorld world) => (Dictionary<ulong, NpcActorProfile>)Field(world, "_actorsByNetworkId");

    private static GameEconomy LoadShortTimedEconomy()
    {
        string source = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string copy = Path.Combine(Path.GetTempPath(), $"carbon-tower-config-{Guid.NewGuid():N}");
        _ = System.IO.Directory.CreateDirectory(copy);
        foreach (string file in System.IO.Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        string tower = File.ReadAllText(Path.Combine(copy, "tower.json"))
            .Replace("\"floorSeconds\": 180", $"\"floorSeconds\": {FloorSeconds}", StringComparison.Ordinal)
            .Replace("\"breakSeconds\": 10", $"\"breakSeconds\": {BreakSeconds}", StringComparison.Ordinal)
            .Replace("\"reconnectSeconds\": 60", $"\"reconnectSeconds\": {ReconnectSeconds}", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(copy, "tower.json"), tower);
        GameEconomy economy = GameEconomy.LoadFromDirectory(copy);
        System.IO.Directory.Delete(copy, recursive: true);
        return economy;
    }

    private WorldDirectory CreateDirectory() => new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
    {
        RiftStore = new InMemoryRiftStore(),
        WorldId = template.WorldId,
        WorldKind = template.WorldKind,
        GeneratorKind = template.GeneratorKind,
        WorldSeed = template.WorldSeed,
        TileSize = template.TileSize,
        Frequency = template.Frequency,
        TickRate = TickRate,
        ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
        CharacterStore = Substitute.For<ICharacterStore>(),
        OutboundSink = this.Sink,
        Economy = Economy,
        Entropy = TestGameplayEntropy.Create(95UL),
        TowerStore = this.Store,
        Time = this.Time,
        Logger = NullLogger.Instance,
    });

    internal sealed record Climber(ulong Connection, CharacterRecord Record);

    internal sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => this.Now;
    }
}
