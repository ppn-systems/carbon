// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.AI.Components;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Environment;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Maps.Building.Beds;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>The shipped worlds with one player in the overworld, and no monster that was not sent for.</summary>
internal sealed class SleepingHost
{
    public const ulong Conn = 31UL;
    public const ulong Friend = 32UL;
    public const ulong Third = 33UL;
    public const ushort Rate = TestWorld.TickRate;
    private static readonly CreatureContent s_quiet = Quiet();
    private readonly ManualClock _time = new();

    public SleepingHost(bool singleplayer = true)
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        this.Directory = TestWorld.CreateDirectory(this.Sink, d => d with
        {
            SingleplayerMode = singleplayer,
            Time = _time,
            Creatures = s_quiet,
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
        this.Enter(Conn, "overworld");
    }

    public RecordingOutboundSink Sink { get; } = new();

    public WorldDirectory Directory { get; }

    public AuthoritativeWorld World => this.Directory.ResolveForConnection(Conn);

    public PlayerState Hero => this.PlayerOf(Conn);

    public IEnumerable<NightSleepState> News => this.NewsOf(Conn);

    public void Enter(ulong connectionId, string worldId, bool looksOn = false)
    {
        this.Directory.TryGetWorld(worldId, out AuthoritativeWorld? world).Should().BeTrue();
        Vector2 spawn = world!.DefaultSpawnWorldPosition;
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), $"Sleeper{connectionId}", 1, default, spawn.X, spawn.Y, 100f, 100f, 0, [], ManualClock.DefaultStart);
        this.Directory.TryEnterWorld(connectionId, record with { WorldId = worldId, LifeEndedOnDay = looksOn ? 1 : 0 }).Status.Should().Be(OpStatus.Ok);
    }

    // A tile east of the player.
    public (int X, int Y) Beside(int tiles)
    {
        Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;
        return ((int)MathF.Floor(at.X / this.World.TileSize) + tiles, (int)MathF.Floor(at.Y / this.World.TileSize));
    }

    public void LieDownAt(float hour, bool lie = true)
    {
        this.Step(2);
        (int x, int y) = this.Beside(1);
        this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBed);
        foreach (AuthoritativeWorld world in this.Directory.Worlds)
        {
            world.Features.Environment.SetTimeOfDayHours(hour, world.CurrentTick, Rate);
        }

        if (lie)
        {
            this.World.TrySetResting(Conn, rest: true).Should().Be(OpStatus.Ok);
            this.Hero.RestMode.Should().BeOneOf(RestMode.Sleeping, RestMode.SleepingComfortable);
        }

        this.Step(1);
    }

    // Puts in the way what takes the offer of a night from a player lying in bed.
    public void Disturb(Against against)
    {
        switch (against)
        {
            case Against.BloodMoon:
                this.World.Features.Environment.SetNightEventManual(NightEventKind.BloodMoon, this.World.CurrentTick, Rate);
                break;
            case Against.FrozenTime:
                this.World.Features.Environment.SetFreeze(true, this.World.CurrentTick, Rate);
                break;
            case Against.Hunted:
                this.SendAHunter();
                break;
            case Against.SomebodyElse:
                this.Enter(Friend, "skyhaven");
                break;
            case Against.OutOfBed when this.Hero.RestMode != RestMode.None:
                this.World.TrySetResting(Conn, rest: false).Should().Be(OpStatus.Ok);
                break;
            case Against.OutOfBed:
            case Against.ByDay:
            case Against.Server:
            default:
                break;
        }
    }

    /// <summary>Puts a bed of their own beside a player of any world, and lies them down in it.</summary>
    public void LieDown(ulong connectionId)
    {
        AuthoritativeWorld world = this.Directory.ResolveForConnection(connectionId);
        PlayerState state = this.PlayerOf(connectionId);
        Vector2 at = world.Simulation.Entities.GetTransform(state.Entity).Position;
        (int x, int y) = ((int)MathF.Floor(at.X / world.TileSize) + 1, (int)MathF.Floor(at.Y / world.TileSize));

        // One bed, one sleeper (ADR-206 D3): whoever stands where another already lay down takes the other side.
        x -= BedSearch.TryGet(world.Chunks.Buildings, world.Chunks.Records, x, y, out _) ? 2 : 0;
        world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBed);
        world.TrySetResting(connectionId, rest: true).Should().Be(OpStatus.Ok);
        this.PlayerOf(connectionId).RestMode.Should().NotBe(RestMode.Sitting, "each has a bed");
    }

    public PlayerState PlayerOf(ulong connectionId)
    {
        this.Directory.ResolveForConnection(connectionId).Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public IEnumerable<NightSleepState> NewsOf(ulong connectionId) =>
        this.Sink.NightSleeps.Where(n => n.ConnectionId == connectionId && n.State != NightSleepState.None).Select(n => n.State);

    public void SendAHunter()
    {
        Entity hunter = this.World.Simulation.SpawnEntity(new Vector2(0f, 0f), radius: 4f);
        AiBrainComponent brain = new(AiState.Idle, Vector2.Zero, 0f, 0f, 0f, 0f) { TargetEntity = this.Hero.Entity };
        this.World.Simulation.Entities.SetComponent(hunter, in brain);
    }

    public async Task<OpStatus> SleepAsync()
    {
        ValueTask<WorldMutationOutcome> pending = this.World.Features.SleepRequests.SubmitSleepUntilDawnAsync(Conn);
        this.Step(1);
        return (await pending.ConfigureAwait(true)).Status;
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Directory.StepFixedTick();
            _time.Advance(TestWorld.TickStep);
        }
    }

    private static CreatureContent Quiet()
    {
        CreatureContent loaded = CreatureContent.LoadDefault();
        return loaded with { Spawning = loaded.Spawning with { PlayerBudget = 0 } };
    }

    public static float HourOf(AuthoritativeWorld world) => world.Features.Environment.ComputeTimeOfDayHours(world.CurrentTick, Rate);
}
