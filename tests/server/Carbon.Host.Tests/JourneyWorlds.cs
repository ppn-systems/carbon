// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>The real worlds with one traveller in the overworld, for journeys there and back.</summary>
internal sealed class JourneyWorlds
{
    public const ulong Conn = 187UL;
    public const uint RecallScroll = 362U;
    private readonly Guid _character = Guid.NewGuid();

    private JourneyWorlds(Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies>? configure) =>
        this.Directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template =>
        {
            AuthoritativeWorldDependencies dependencies = TestWorld.Dependencies(template, this.Sink) with
            {
                NameMask = new ChatProfanityMask([]),
                Creatures = TestCreatures.WithoutWanderers(),
            };
            dependencies = dependencies.WithBounties(TestWorld.EphemeralDatabase.Bounties);
            return configure?.Invoke(dependencies) ?? dependencies;
        });

    public RecordingOutboundSink Sink { get; } = new();

    public WorldDirectory Directory { get; }

    public AuthoritativeWorld World => this.Directory.ResolveForConnection(Conn);

    public PlayerState Hero
    {
        get
        {
            this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
            return state!;
        }
    }

    public Vector2 Position => this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;

    /// <summary>Enters a new traveller, or the one <paramref name="enters"/> makes of them.</summary>
    public static async Task<JourneyWorlds> StartAsync(
        Func<CharacterRecord, AuthoritativeWorld[], CharacterRecord>? enters = null,
        Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies>? configure = null)
    {
        JourneyWorlds worlds = new(configure);
        await worlds.Directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        AuthoritativeWorld overworld = worlds.Directory.Worlds.Single(w => w.WorldId == "overworld");
        Vector2 spawn = overworld.DefaultSpawnWorldPosition;
        CharacterRecord hero = new(
            worlds._character, Guid.NewGuid(), "Walker", 1, new CharacterLook(1, 0, []), spawn.X, spawn.Y, 100f, 100f, 0, [],
            ManualClock.DefaultStart, WorldId: "overworld");
        hero = enters?.Invoke(hero, [.. worlds.Directory.Worlds]) ?? hero;
        worlds.Directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        return worlds;
    }

    /// <summary>Signs out and in again, with the record as it was on leaving.</summary>
    public void SignOutAndIn()
    {
        AuthoritativeWorld world = this.World;
        world.TrySnapshotAndLeaveForTransfer(Conn, out CharacterRecord? left, out _, out _).Should().BeTrue();
        world.TryEnterWorld(Conn, left!).Status.Should().Be(OpStatus.Ok);
        this.Directory.StepFixedTick();
    }

    /// <summary>Reads the recall scroll and lets the ticks run through the preparation.</summary>
    public void ReadScroll()
    {
        this.Hero.Inventory.SetSlot(0, new ItemSlot(RecallScroll, 1));
        this.World.TrySelectHotbarSlot(Conn, 0).Should().Be(OpStatus.Ok);
        this.Directory.EnqueueAttackInput(Conn, 0UL, Vector2.Zero, 0);
        for (int tick = 0; tick < JourneySteps.LongestTicks; tick++)
        {
            this.Directory.StepFixedTick();
        }
    }

    public void StandAt(Vector2 position) =>
        this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(position));

    public void StandOn(int tileX, int tileY) => this.StandAt(new Vector2((tileX + 0.5f) * 32f, (tileY + 0.5f) * 32f));

    /// <summary>How many tiles the traveller stands from the tile, on the farther axis.</summary>
    public int TilesFrom((int X, int Y) tile)
    {
        Vector2 at = this.Position;
        return Math.Max(Math.Abs((int)MathF.Floor(at.X / 32f) - tile.X), Math.Abs((int)MathF.Floor(at.Y / 32f) - tile.Y));
    }

    /// <summary>Raises an owned waystone on open ground beside the offset from the spawn, and stands the traveller beside it.</summary>
    public (int X, int Y) RaiseWaystone(int east, int south)
    {
        AuthoritativeWorld overworld = this.World;
        (int sx, int sy) = overworld.Chunks.SpawnTile;
        (int X, int Y) stone = OpenGround(overworld, sx + east, sy + south);
        this.PlaceOwned(stone.X, stone.Y, StructureKind.Waystone);
        this.StandOn(stone.X - 1, stone.Y);
        return stone;
    }

    /// <summary>Puts a structure of the traveller's own on a tile of the world they are in.</summary>
    public void PlaceOwned(int tileX, int tileY, StructureKind kind)
    {
        AuthoritativeWorld world = this.World;
        world.Chunks.Buildings.ForcePlaceStructure(tileX, tileY, kind);
        world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta).Should().BeTrue();
        delta!.Buildings.SetStructureRecord(
            Chunk2D.ToLocalCoord(tileX),
            Chunk2D.ToLocalCoord(tileY),
            new StructureRecord(StructureOwners.OwnerIdOf(_character), 0, 0, StructureRotation.North, StructureKind.None));
        world.Chunks.ImportDelta(delta).Should().BeTrue();
    }

    /// <summary>Walks to the overworld's balloon and flies up.</summary>
    public async Task BalloonUpAsync()
    {
        (int x, int y) = OverworldBalloon.WalkTo(this.World, Conn);
        await this.InteractAsync("skyhaven", x, y).ConfigureAwait(true);
    }

    /// <summary>Walks to the dock in Skyhaven and flies down.</summary>
    public async Task BalloonDownAsync()
    {
        this.World.WorldId.Should().Be("skyhaven");
        this.StandOn(0, 40);
        await this.InteractAsync("overworld", 0, 41).ConfigureAwait(true);
    }

    /// <summary>Stands beside the stone and travels by it to Skyhaven.</summary>
    public async Task WaystoneUpAsync((int X, int Y) stone)
    {
        this.StandOn(stone.X - 1, stone.Y);
        ValueTask<WaystoneListOutcome> listing = this.Directory.Travel.SubmitWaystoneCommandAsync(Conn, WorldAsks.Waystone.List, stone.X, stone.Y, string.Empty);
        this.Directory.StepFixedTick();
        WaystoneListOutcome list = await listing.ConfigureAwait(true);
        ulong sky = list.Entries.Single(e => e.Kind == WaystoneDestinationKind.Skyhaven).Id;
        await this.InteractAsync(WorldPortalTargets.WaystoneTravelPrefix + sky.ToString(CultureInfo.InvariantCulture), stone.X, stone.Y)
            .ConfigureAwait(true);
    }

    /// <summary>Asks for the journey and lets the ticks run until the traveller has arrived.</summary>
    public async Task InteractAsync(string target, int tileX, int tileY)
    {
        AuthoritativeWorld from = this.World;
        WorldTransferOutcome outcome = await this.Directory.JourneyAsync(Conn, target, tileX, tileY).ConfigureAwait(true);
        outcome.Status.Should().Be(OpStatus.Ok);
        this.World.Should().NotBeSameAs(from);
    }

    public static (int X, int Y) OpenGround(AuthoritativeWorld world, int x, int y)
    {
        for (int radius = 0; radius < 40; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (IsOpen(world, x + dx, y + dy))
                    {
                        return (x + dx, y + dy);
                    }
                }
            }
        }

        throw new InvalidOperationException("No open ground near the offset.");
    }

    private static bool IsOpen(AuthoritativeWorld world, int x, int y)
    {
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                _ = world.Chunks.Chunks.LoadTile(x + dx, y + dy);
                if (!world.Chunks.NavGrid.IsWalkable(x + dx, y + dy))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
