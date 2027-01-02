// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using Carbon.Application.World.Tower;
using Microsoft.Extensions.Logging;
using FluentAssertions;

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

    private readonly ILogger? _log;
    private SharedWorldState? _shared;
    private ulong _nextConnection = 500UL;

    public TowerWorldFixture(TowerStore? store = null, ILogger? log = null)
    {
        _log = log;
        this.Store = store ?? TestWorld.EphemeralDatabase.Tower;
        this.Sink = new RecordingSink();
        this.Directory = this.CreateDirectory();
        this.Directory.TryGetWorld("tower", out AuthoritativeWorld? tower).Should().BeTrue();
        this.Directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town).Should().BeTrue();
        this.Tower = tower!;
        this.Town = town!;
    }

    public static GameEconomy Economy => s_economy.Value;

    public TowerStore Store { get; }

    /// <summary>The one ledger of the worlds, whose write a test may hold or fail.</summary>
    public TowerLedger TowerLedger => _shared!.TowerLedger;

    public ManualClock Time { get; } = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    public RecordingSink Sink { get; }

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
            UpdatedAtUtc: ManualClock.DefaultStart,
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

    public async Task<TowerStatusSnapshot> SendAsync(Climber climber, WorldAsks.Tower action, int floor = 0) =>
        await this.Directory.SubmitTowerCommandAsync(climber.Connection, action, this.KeeperNetworkId, (ushort)floor).ConfigureAwait(false);

    /// <summary>Takes what waits and runs the tick that hands it over.</summary>
    public async Task<TowerStatusSnapshot> ClaimAsync(Climber climber)
    {
        Task<TowerStatusSnapshot> claim = this.SendAsync(climber, WorldAsks.Tower.Claim);
        this.Town.StepFixedTick();
        return await claim.ConfigureAwait(false);
    }

    /// <summary>Records floors as passed already, without pay.</summary>
    public async Task PassedAsync(Climber climber, int floor) =>
        _ = await this.Store.PassAsync(climber.Record.Id, floor, static (_, _) => default).ConfigureAwait(false);

    /// <summary>Records floors as passed, so what they pay waits at the keeper.</summary>
    public async Task WaitingAsync(Climber climber, int floor, TowerProgressRecord pay) =>
        _ = await this.Store.PassAsync(climber.Record.Id, floor, (_, at) => at == floor ? pay : default).ConfigureAwait(false);

    /// <summary>The pay pushes one climber has had, oldest first.</summary>
    public List<TowerStatusSnapshot> Pays(Climber climber) =>
        [.. this.Sink.TowerStatuses.Where(s => s.ConnectionId == climber.Connection && s.Status.PaidFloor > 0).Select(s => s.Status)];

    /// <summary>Ticks the tower until the floor's pay was handed over; it is stored off the tick.</summary>
    public async Task<TowerStatusSnapshot> PaidAsync(Climber climber, int floor)
    {
        for (int tick = 0; tick < 500; tick++)
        {
            foreach (TowerStatusSnapshot pay in this.Pays(climber))
            {
                if (pay.PaidFloor == floor)
                {
                    return pay;
                }
            }

            this.Tower.StepFixedTick();
            await Task.Delay(2).ConfigureAwait(false);
        }

        throw new TimeoutException($"floor {floor} was never paid");
    }

    /// <summary>Enters at <paramref name="floor"/> and ticks until its wave stands.</summary>
    public async Task EnterAsync(Climber climber, int floor = 1)
    {
        TowerStatusSnapshot reply = await this.SendAsync(climber, WorldAsks.Tower.Enter, floor).ConfigureAwait(false);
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

    public TowerStatusSnapshot LastStatus(Climber climber) =>
        this.Sink.TowerStatuses.Last(s => s.ConnectionId == climber.Connection && s.Status.PaidFloor == 0).Status;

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
        PlayerRegistry players = WorldProbe.Players(this.WorldOf(climber));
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

    private static WorldSimulation Simulation(AuthoritativeWorld world) => world.Simulation;

    private static Dictionary<ulong, NpcActorProfile> Actors(AuthoritativeWorld world) => WorldProbe.Actors(world);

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

    private WorldDirectory CreateDirectory()
    {
        _shared = null;
        return new(WorldTemplateCatalog.LoadEmbedded(), this.Dependencies);
    }

    private AuthoritativeWorldDependencies Dependencies(WorldTemplate template)
    {
        SharedWorldState shared = new(this.Store);

        // The directory gives every world the state of the first one built.
        _shared ??= shared;
        AuthoritativeWorldDependencies built = TestWorld.Dependencies(template, this.Sink) with
        {
            TickRate = TickRate,
            Economy = Economy,
            Entropy = TestGameplayEntropy.Create(95UL),
            Shared = shared,
            Time = this.Time,
        };
        return _log is null ? built : built with { Logger = _log };
    }

    internal sealed record Climber(ulong Connection, CharacterRecord Record);
}
