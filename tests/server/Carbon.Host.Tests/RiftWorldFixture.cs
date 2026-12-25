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
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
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
/// The shipped worlds with parties behind a <see cref="WorldDirectory"/>, with short rift times so a run fits a test.
/// Rooms are cleared by removing the monsters.
/// </summary>
internal sealed class RiftWorldFixture : IDisposable
{
    public const int TickRate = 30;
    public const int RunSeconds = 120;
    public const int OfferSeconds = 3;
    public const int RespawnSeconds = 1;
    public const int PenaltySeconds = 10;
    public const int ReconnectSeconds = 8;
    public const int BonusSecondsLeft = 60;

    private static readonly Lazy<GameEconomy> s_economy = new(LoadShortTimedEconomy);

    private ulong _nextConnection = 700UL;

    private readonly TimeProvider? _riftTime;

    /// <param name="store">Where rift progress is kept.</param>
    /// <param name="riftTime">The clock of the rift world alone, to make that world fail.</param>
    public RiftWorldFixture(IRiftStore? store = null, TimeProvider? riftTime = null)
    {
        _riftTime = riftTime;
        this.Store = store ?? new InMemoryRiftStore();
        this.Build();
    }

    public static GameEconomy Economy => s_economy.Value;

    public IRiftStore Store { get; }

    public TowerWorldFixture.FixedTime Time { get; } = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    public RecordingOutboundSink Sink { get; } = new();

    public PartyFixture.FakeNotices Notices { get; private set; } = null!;

    public PartyService Parties { get; private set; } = null!;

    public WorldDirectory Directory { get; private set; } = null!;

    public AuthoritativeWorld Rift { get; private set; } = null!;

    public AuthoritativeWorld Town { get; private set; } = null!;

    /// <summary>A new process over the same store: what a server restart leaves behind.</summary>
    public void Restart() => this.Build();

    /// <summary>A character standing next to the Rift Keeper in Skyhaven.</summary>
    public Hero Join(string name, CharacterRecord? saved = null)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(bag);
        CharacterRecord record = saved ?? new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            Power: 500UL,
            Look: default,
            PositionX: 8.5f * 32f,
            PositionY: -4.5f * 32f,
            CurrentHealth: 100f,
            MaxHealth: 100f,
            SelectedHotbarSlot: 2,
            InventoryBlob: InventoryBinaryCodec.Serialize(bag),
            UpdatedAtUtc: DateTimeOffset.UtcNow,
            WorldId: "skyhaven");
        ulong connection = ++_nextConnection;
        this.Directory.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        this.Parties.OnPlayerEntered(connection, record.Id, record.Name, connection);
        this.Step(1);
        Hero hero = new(connection, record);
        if (saved is null)
        {
            this.StandByKeeper(hero);
        }

        return hero;
    }

    /// <summary>Joins the players and puts them in one party, the first leading.</summary>
    public Hero[] Party(params string[] names)
    {
        Hero[] heroes = new Hero[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            heroes[i] = this.Join(names[i]);
            if (i > 0)
            {
                this.Parties.Command(heroes[0].Connection, PartyAction.Invite, names[i]);
                this.Notices.Answer(heroes[i].Connection, accept: true);
            }
        }

        return heroes;
    }

    public ulong KeeperNetworkId =>
        Actors(this.Town).First(a => a.Value.Kind == EntityKind.Npc && a.Value.ArchetypeId == WorldActorCatalog.RiftKeeper).Key;

    public async Task<RiftStatusSnapshot> SendAsync(Hero hero, RiftAction action, int tier = 0) =>
        await this.Directory.SubmitRiftCommandAsync(hero.Connection, action, this.KeeperNetworkId, (byte)tier).ConfigureAwait(false);

    /// <summary>The leader opens, every other member agrees, and the run's first room stands.</summary>
    public async Task StartAsync(Hero[] heroes, int tier = 1)
    {
        (await this.SendAsync(heroes[0], RiftAction.Open, tier).ConfigureAwait(false)).Error.Should().Be(RiftError.None);
        for (int i = 1; i < heroes.Length; i++)
        {
            (await this.SendAsync(heroes[i], RiftAction.Agree).ConfigureAwait(false)).Error.Should().Be(RiftError.None);
        }

        this.Step(3);
    }

    /// <summary>Makes the next offer of these members draw exactly this pair.</summary>
    public void Force(Hero[] heroes, RiftModifier first, RiftModifier second) =>
        this.Rift.RiftLedger!.Hold([.. heroes.Select(h => h.Record.Id)], first, second, this.Time.GetUtcNow(), TimeSpan.FromMinutes(10));

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Directory.StepFixedTick();
        }
    }

    public void StepSeconds(int seconds) => this.Step(seconds * TickRate);

    public AuthoritativeWorld WorldOf(Hero hero) => this.Directory.ResolveForConnection(hero.Connection);

    public RiftStatusSnapshot LastStatus(Hero hero) => this.Sink.RiftStatuses.Last(s => s.ConnectionId == hero.Connection).Status;

    public IEnumerable<RiftStatusSnapshot> Statuses(Hero hero) => this.Sink.RiftStatuses.Where(s => s.ConnectionId == hero.Connection).Select(s => s.Status);

    public List<(Entity Entity, ulong NetworkId, NpcActorProfile Profile, Vector2 Position)> Monsters()
    {
        WorldSimulation simulation = Simulation(this.Rift);
        List<(Entity, ulong, NpcActorProfile, Vector2)> monsters = [];
        foreach (KeyValuePair<ulong, NpcActorProfile> actor in Actors(this.Rift))
        {
            if (actor.Value.Kind == EntityKind.Monster && simulation.TryGetEntityByNetworkId(actor.Key, out Entity entity) && simulation.Entities.HasTransform(entity))
            {
                monsters.Add((entity, actor.Key, actor.Value, simulation.Entities.GetTransform(entity).Position));
            }
        }

        return monsters;
    }

    /// <summary>Removes the standing monsters and waits out the break, until the next room stands.</summary>
    public void ClearRoom()
    {
        WorldSimulation simulation = Simulation(this.Rift);
        foreach ((Entity entity, _, _, _) in this.Monsters())
        {
            simulation.DespawnEntity(entity);
        }

        this.StepSeconds(4);
    }

    /// <summary>Clears the three rooms and the boss.</summary>
    public void Win()
    {
        for (int room = 0; room < 4; room++)
        {
            this.ClearRoom();
        }
    }

    public PlayerState State(Hero hero)
    {
        PlayerRegistry players = (PlayerRegistry)Field(this.WorldOf(hero), "_players");
        players.TryGetByConnection(hero.Connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public WorldSimulation SimulationOf(Hero hero) => Simulation(this.WorldOf(hero));

    public HealthComponent Health(Hero hero) => this.SimulationOf(hero).Entities.GetHealth(this.State(hero).Entity);

    public void SetHealth(Hero hero, float current) =>
        this.SimulationOf(hero).Entities.SetHealth(this.State(hero).Entity, new HealthComponent(current, this.Health(hero).Max));

    public Vector2 Position(Hero hero) => this.SimulationOf(hero).Entities.GetTransform(this.State(hero).Entity).Position;

    public void Move(Hero hero, Vector2 position)
    {
        Entity entity = this.State(hero).Entity;
        WorldSimulation simulation = this.SimulationOf(hero);
        simulation.Entities.SetTransform(entity, simulation.Entities.GetTransform(entity) with { Position = position });
    }

    public void StandByKeeper(Hero hero) =>
        this.Move(hero, Simulation(this.Town).Entities.GetTransform(Entity(this.Town, this.KeeperNetworkId)).Position);

    /// <summary>Kills a player by the server's own death path.</summary>
    public void Kill(Hero hero)
    {
        AuthoritativeWorld world = this.WorldOf(hero);
        lock (typeof(AuthoritativeWorld).GetField("_gate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!)
        {
            _ = typeof(AuthoritativeWorld).GetMethod("KillPlayerLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(world, [this.State(hero), 0UL, this.Position(hero), DeathCause.Unknown]);
        }
    }

    /// <summary>Saves the character and drops the connection, the way a lost link does.</summary>
    public async Task<CharacterRecord> DisconnectAsync(Hero hero)
    {
        AuthoritativeWorld world = this.WorldOf(hero);
        CharacterRecord record = hero.Record with
        {
            WorldId = world.WorldId,
            PositionX = this.Position(hero).X,
            PositionY = this.Position(hero).Y,
            CurrentHealth = this.Health(hero).Current,
        };
        await Task.Yield();
        _ = this.Directory.LeaveWorld(hero.Connection);
        this.Parties.OnPlayerLeft(hero.Connection);
        return record;
    }

    public void Dispose()
    {
        // Worlds hold no unmanaged state; the fixture is disposable so tests can scope it.
    }

    private static Entity Entity(AuthoritativeWorld world, ulong networkId)
    {
        _ = Simulation(world).TryGetEntityByNetworkId(networkId, out Entity entity);
        return entity;
    }

    private static object Field(AuthoritativeWorld world, string name) =>
        typeof(AuthoritativeWorld).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static WorldSimulation Simulation(AuthoritativeWorld world) => (WorldSimulation)Field(world, "_simulation");

    private static Dictionary<ulong, NpcActorProfile> Actors(AuthoritativeWorld world) => (Dictionary<ulong, NpcActorProfile>)Field(world, "_actorsByNetworkId");

    private static GameEconomy LoadShortTimedEconomy()
    {
        string source = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string copy = Path.Combine(Path.GetTempPath(), $"carbon-rift-config-{Guid.NewGuid():N}");
        _ = System.IO.Directory.CreateDirectory(copy);
        foreach (string file in System.IO.Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        string rift = File.ReadAllText(Path.Combine(copy, "rift.json"))
            .Replace("\"runSeconds\": 900", $"\"runSeconds\": {RunSeconds}", StringComparison.Ordinal)
            .Replace("\"offerSeconds\": 30", $"\"offerSeconds\": {OfferSeconds}", StringComparison.Ordinal)
            .Replace("\"respawnSeconds\": 10", $"\"respawnSeconds\": {RespawnSeconds}", StringComparison.Ordinal)
            .Replace("\"deathPenaltySeconds\": 30", $"\"deathPenaltySeconds\": {PenaltySeconds}", StringComparison.Ordinal)
            .Replace("\"reconnectSeconds\": 60", $"\"reconnectSeconds\": {ReconnectSeconds}", StringComparison.Ordinal)
            .Replace("\"bonusSecondsLeft\": 300", $"\"bonusSecondsLeft\": {BonusSecondsLeft}", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(copy, "rift.json"), rift);
        GameEconomy economy = GameEconomy.LoadFromDirectory(copy);
        System.IO.Directory.Delete(copy, recursive: true);
        return economy;
    }

    private void Build()
    {
        this.Notices = new PartyFixture.FakeNotices();
        this.Parties = new PartyService(new PartyRules(), new PartyFixture.FakeSink(), this.Notices, time: this.Time);
        this.Directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
        {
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
            Entropy = TestGameplayEntropy.Create(106UL),
            RiftStore = this.Store,
            Time = template.WorldId == "rift" && _riftTime is not null ? _riftTime : this.Time,
            Logger = NullLogger.Instance,
        });
        this.Directory.AttachParties(this.Parties);
        _ = this.Directory.TryGetWorld("rift", out AuthoritativeWorld? rift);
        _ = this.Directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town);
        rift!.Notices = this.Notices;
        this.Rift = rift;
        this.Town = town!;
    }

    internal sealed record Hero(ulong Connection, CharacterRecord Record);
}
