// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Chat;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Choosing where a waystone takes its owner, and naming it (ADR-126).</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WaystoneTravelWorldTests
{
    private const ulong Conn = 128UL;

    [Fact]
    public async Task List_NamesEveryOwnedWaystone_AndTravelGoesToTheChosenOne()
    {
        Fixture f = new();
        await f.StartAsync().ConfigureAwait(true);

        WaystoneListOutcome list = await f.CommandAsync(WaystoneCommandKind.List).ConfigureAwait(true);

        list.Status.Should().Be(OpStatus.Ok);
        list.Entries.Where(e => e.Kind == WaystoneDestinationKind.Waystone).Select(e => e.TileX)
            .Should().BeEquivalentTo([f.NearX, f.FarX]);
        list.Entries.Should().ContainSingle(e => e.Kind == WaystoneDestinationKind.Skyhaven);

        WaystoneEntry far = list.Entries.Single(e => e.TileX == f.FarX && e.Kind == WaystoneDestinationKind.Waystone);
        (await f.TravelAsync(far.Id).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.World.Simulation.Entities.GetTransform(f.Hero.Entity).Position.X.Should().BeApproximately((f.FarX + 0.5f) * 32f, 96f);
    }

    [Fact]
    public async Task Travel_IsRefused_WhenTheStoneUsedIsFar_TheTargetIsGone_OrTheTravellerFights()
    {
        Fixture f = new();
        await f.StartAsync().ConfigureAwait(true);
        WaystoneListOutcome list = await f.CommandAsync(WaystoneCommandKind.List).ConfigureAwait(true);
        ulong far = list.Entries.Single(e => e.TileX == f.FarX && e.Kind == WaystoneDestinationKind.Waystone).Id;

        (await f.TravelAsync(far, f.FarX, f.Y).ConfigureAwait(true)).Should().Be(OpStatus.OutOfRange);
        (await f.TravelAsync(far + 1UL).ConfigureAwait(true)).Should().Be(OpStatus.NotFound);

        f.World.StepFixedTick();
        f.Hero.LastCombatDamageTick = f.World.CurrentTick;
        (await f.TravelAsync(far).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        f.Hero.LastCombatDamageTick = 0UL;

        f.World.Chunks.Buildings.TryDemolishStructure(f.FarX, f.Y).Should().BeTrue();
        (await f.TravelAsync(far).ConfigureAwait(true)).Should().Be(OpStatus.NotFound);
    }

    [Fact]
    public async Task Travel_OfADeadPlayer_IsRefusedAndTheyStayDead()
    {
        Fixture f = new();
        await f.StartAsync().ConfigureAwait(true);
        WaystoneListOutcome list = await f.CommandAsync(WaystoneCommandKind.List).ConfigureAwait(true);
        ulong far = list.Entries.Single(e => e.TileX == f.FarX && e.Kind == WaystoneDestinationKind.Waystone).Id;
        await f.KillAsync().ConfigureAwait(true);

        OpStatus status = await f.TravelAsync(far).ConfigureAwait(true);

        status.Should().NotBe(OpStatus.Ok);
        f.World.IsPlayerDead(Conn).Should().BeTrue("a journey would have revived them");
    }

    [Theory]
    [InlineData("farm2", OpStatus.Ok)]
    [InlineData("", OpStatus.Ok)]
    [InlineData("My Farm", OpStatus.Invalid)]
    [InlineData("abcdefghijklmnopqrstuvwxy", OpStatus.Invalid)]
    [InlineData("bad", OpStatus.Invalid)]
    public async Task Rename_KeepsOnlyNamesTheRulesAllow(string name, OpStatus expected)
    {
        Fixture f = new();
        await f.StartAsync().ConfigureAwait(true);

        WaystoneListOutcome outcome = await f.CommandAsync(WaystoneCommandKind.Rename, name).ConfigureAwait(true);

        outcome.Status.Should().Be(expected);
        f.NameAt(f.NearX).Should().Be(expected == OpStatus.Ok ? name : string.Empty);
    }

    [Fact]
    public async Task Rename_OfAnotherPlayersWaystone_IsForbidden()
    {
        Fixture f = new();
        await f.StartAsync().ConfigureAwait(true);
        f.Build(f.NearX, f.Y, ownerId: 12345UL);

        WaystoneListOutcome outcome = await f.CommandAsync(WaystoneCommandKind.Rename, "mine").ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Forbidden);
        f.NameAt(f.NearX).Should().BeEmpty();
    }

    private sealed class Fixture
    {
        private readonly WorldDirectory _directory;
        private readonly Guid _character = Guid.NewGuid();

        public Fixture() =>
            _directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                WorldSeed = template.WorldSeed,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                TickRate = 30,
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = Substitute.For<ICharacterStore>(),
                BountyStore = new InMemoryBountyStore(),
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
                NameMask = new ChatProfanityMask(["bad"]),
                Creatures = TestCreatures.WithoutWanderers(),
                Time = new ManualClock(),
            });

        public AuthoritativeWorld World { get; private set; } = null!;

        public int NearX { get; private set; }

        public int FarX => this.NearX + 60;

        public int Y { get; private set; }

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public async Task StartAsync()
        {
            await _directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
            this.World = _directory.Worlds.Single(w => w.WorldId == "overworld");
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            CharacterRecord hero = new(
                _character, Guid.NewGuid(), "Walker", 1, new CharacterLook(1, 0, []), spawn.X, spawn.Y, 100f, 100f, 0, [],
                ManualClock.DefaultStart, WorldId: "overworld");
            _directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;
            this.NearX = (int)MathF.Floor(at.X / 32f) + 1;
            this.Y = (int)MathF.Floor(at.Y / 32f);
            ulong owner = Carbon.Application.World.Construction.ConstructionService.OwnerIdOf(_character);
            this.Build(this.NearX, this.Y, owner);
            this.Build(this.FarX, this.Y, owner);
        }

        /// <summary>Puts a waystone with an owner on the tile.</summary>
        public void Build(int x, int y, ulong ownerId)
        {
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.Waystone);
            this.Delta(x, y).SetStructureRecord(
                Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), new StructureRecord(ownerId, 0, 0, StructureRotation.North, StructureKind.None));
            this.World.Chunks.ImportDelta(this.Delta(x, y)).Should().BeTrue();
        }

        public string NameAt(int x) => this.Delta(x, this.Y).StructureNameAt(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(this.Y));

        public async Task<WaystoneListOutcome> CommandAsync(WaystoneCommandKind kind, string name = "")
        {
            ValueTask<WaystoneListOutcome> pending = _directory.SubmitWaystoneCommandAsync(Conn, kind, this.NearX, this.Y, name);
            _directory.StepFixedTick();
            return await pending.ConfigureAwait(true);
        }

        public async Task KillAsync()
        {
            ValueTask<WorldAdminOutcome> kill = this.World.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.KillTarget, ActorConnectionId: Conn, TargetConnectionId: Conn));
            _directory.StepFixedTick();
            (await kill.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        }

        public Task<OpStatus> TravelAsync(ulong id) => this.TravelAsync(id, this.NearX, this.Y);

        public async Task<OpStatus> TravelAsync(ulong id, int stoneX, int stoneY)
        {
            string target = WorldPortalTargets.WaystoneTravelPrefix + id.ToString(CultureInfo.InvariantCulture);
            WorldTransferOutcome outcome = await _directory.SubmitPortalInteractAsync(Conn, target, stoneX, stoneY).ConfigureAwait(true);
            return outcome.Status;
        }

        private ChunkDelta Delta(int x, int y)
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
            return delta!;
        }
    }
}
