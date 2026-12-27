// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social.Notices;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>Home is the bed slept in last, and a traveller arrives beside it, not inside it (ADR-139).</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class HomeBedTests
{
    private const ulong Conn = 2391UL;
    private const ulong HostConn = 2392UL;
    private const float Tile = 32f;

    private static readonly Guid s_sleeper = Guid.Parse("23900000-0000-0000-0000-000000000001");
    private static readonly Guid s_host = Guid.Parse("23900000-0000-0000-0000-000000000002");

    // The first bed built is the one an unordered set answers, and it has the lower row.
    private static readonly (int X, int Y) s_first = (5, 0);
    private static readonly (int X, int Y) s_second = (10, 4);
    private static readonly (int X, int Y) s_stone = (0, -2);

    [Theory]
    [OnEachProvider]
    public async Task Recall_AfterSleepingInTheSecondBedAndARestart_GoesToThatBed(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord record;
        using (Home before = new(stores))
        {
            record = before.NewCharacter(s_sleeper, "Sleeper");
            AccountRecord account = new(record.AccountId, "sleeper", "SLEEPER", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false);
            (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
            (await stores.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            before.Build(s_first, s_sleeper);
            before.Build(s_second, s_sleeper);
            before.Enter(Conn, record);
            before.SleepBeside(Conn, s_second);
            await before.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        CharacterRecord stored = (await stores.Characters.FindByIdAsync(s_sleeper).ConfigureAwait(true))!;
        using Home after = new(stores);
        // The other order, as a store may hand the structures out.
        after.Build(s_second, s_sleeper);
        after.Build(s_first, s_sleeper);
        after.Enter(Conn, stored);

        (int X, int Y) arrived = await after.RecallAsync(Conn, s_sleeper).ConfigureAwait(true);

        after.ShouldBeBeside(arrived, s_second);
    }

    [Fact]
    public void Sleeping_TellsThePlayerOnlyWhenTheHomeChanges()
    {
        using Home home = new(stores: null);
        home.Build(s_first, s_sleeper);
        home.Build(s_second, s_sleeper);
        home.Enter(Conn, home.NewCharacter(s_sleeper, "Sleeper"));

        home.SleepBeside(Conn, s_first);
        home.HomesTold.Should().Be(1);

        home.SleepBeside(Conn, s_first);
        home.HomesTold.Should().Be(1, "the same bed again is no news");

        home.SleepBeside(Conn, s_second);
        home.HomesTold.Should().Be(2);
    }

    [Fact]
    public async Task Recall_WhenTheHomeBedIsBroken_GoesToTheOwnedBedWithTheLowestRow()
    {
        using Home home = new(stores: null);
        (int X, int Y) low = (-8, -5);
        home.Build(s_first, s_sleeper);
        home.Build(low, s_sleeper);
        home.Build(s_second, s_sleeper);
        home.Enter(Conn, home.NewCharacter(s_sleeper, "Sleeper"));
        home.SleepBeside(Conn, s_second);
        home.Remove(s_second);

        (int X, int Y) arrived = await home.RecallAsync(Conn, s_sleeper).ConfigureAwait(true);

        home.ShouldBeBeside(arrived, low);
    }

    [Fact]
    public async Task Recall_AsAGuest_GoesToTheHostsBed_UntilTheRightIsTakenBack()
    {
        using Home home = new(stores: null);
        home.Build(s_first, s_sleeper);
        home.Build(s_second, s_host);
        home.Enter(Conn, home.NewCharacter(s_sleeper, "Sleeper"));
        home.Enter(HostConn, home.NewCharacter(s_host, "Host"));
        home.World.TryUpdateBuildPermission(HostConn, "Sleeper", allow: true).Should().Be(OpStatus.Ok);
        home.SleepBeside(Conn, s_second);

        home.ShouldBeBeside(await home.RecallAsync(Conn, s_sleeper).ConfigureAwait(true), s_second);

        home.World.TryUpdateBuildPermission(HostConn, "Sleeper", allow: false).Should().Be(OpStatus.Ok);
        home.ShouldBeBeside(await home.RecallAsync(Conn, s_sleeper).ConfigureAwait(true), s_first);
    }

    [Fact]
    public async Task Sleeping_InAStrangersBed_DoesNotMakeItHome()
    {
        using Home home = new(stores: null);
        home.Build(s_first, s_sleeper);
        home.Build(s_second, s_host);
        home.Enter(Conn, home.NewCharacter(s_sleeper, "Sleeper"));
        home.SleepBeside(Conn, s_second);

        home.ShouldBeBeside(await home.RecallAsync(Conn, s_sleeper).ConfigureAwait(true), s_first);
    }

    [Fact]
    public async Task Recall_ToABedWalledOnThreeSides_PutsTheTravellerOnTheOpenSide()
    {
        using Home home = new(stores: null);
        home.Build(s_first, s_sleeper);
        (int x, int y) = s_first;
        foreach ((int X, int Y) wall in new[] { (x, y - 1), (x - 1, y), (x - 1, y + 1), (x + 1, y), (x + 1, y + 1) })
        {
            home.Wall(wall);
        }

        home.Enter(Conn, home.NewCharacter(s_sleeper, "Sleeper"));

        (int X, int Y) arrived = await home.RecallAsync(Conn, s_sleeper).ConfigureAwait(true);

        arrived.Should().Be((x, y + 2));
        Vector2 put = home.Position(Conn);
        home.Step(3);
        home.Position(Conn).Should().Be(put, "nothing pushes a traveller out of a free tile");
    }

    [Fact]
    public async Task Recall_ToABedWalledAllRound_EndsOnThePlaza()
    {
        using Home home = new(stores: null);
        home.Build(s_first, s_sleeper);
        (int x, int y) = s_first;
        for (int dy = -1; dy <= 2; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx != 0 || dy is -1 or 2)
                {
                    home.Wall((x + dx, y + dy));
                }
            }
        }

        home.Enter(Conn, home.NewCharacter(s_sleeper, "Sleeper"));

        WorldTransferOutcome outcome = await home.AskRecallAsync(Conn, s_sleeper).ConfigureAwait(true);

        outcome.WorldId.Should().Be(home.Directory.DefaultWorld.WorldId);
    }

    /// <summary>A server whose overworld has a waystone of the sleeper to travel home from. Tiles count from the spawn.</summary>
    private sealed class Home : IDisposable
    {
        public Home(PersistenceStores? stores)
        {
            this.Directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(
                template, template.WorldId == "overworld" ? _sink : new RecordingOutboundSink()) with
            {
                ChunkDeltaStore = stores?.ChunkDeltas ?? NSubstitute.Substitute.For<IChunkDeltaStore>(),
                CharacterStore = stores?.Characters ?? NSubstitute.Substitute.For<ICharacterStore>(),
                WorldRows = new InMemoryWorldRowsStore(characters: stores?.Characters ?? NSubstitute.Substitute.For<ICharacterStore>(), chunks: stores?.ChunkDeltas ?? NSubstitute.Substitute.For<IChunkDeltaStore>()),
            });
            this.World = this.Directory.Worlds.Single(w => w.WorldId == "overworld");
            this.SpawnX = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / Tile);
            this.SpawnY = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / Tile);
        }

        private readonly RecordingOutboundSink _sink = new();

        public WorldDirectory Directory { get; }

        /// <summary>How often the overworld told the player of a new home.</summary>
        public int HomesTold => _sink.SystemNotices.Count(notice => notice.Kind == SystemNoticeKind.HomeSet);

        public AuthoritativeWorld World { get; }

        private int SpawnX { get; }

        private int SpawnY { get; }

        public CharacterRecord NewCharacter(Guid id, string name) => new(
            id,
            Guid.NewGuid(),
            name,
            1,
            default,
            (this.SpawnX + 0.5f) * Tile,
            (this.SpawnY + 0.5f) * Tile,
            100f,
            100f,
            0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
            ManualClock.DefaultStart,
            WorldId: "overworld");

        public void Enter(ulong connectionId, CharacterRecord record)
        {
            this.Directory.TryEnterWorld(connectionId, record).Status.Should().Be(OpStatus.Ok);
            this.Step(1);
        }

        /// <summary>Builds a bed of the owner, one tile wide and two long.</summary>
        public void Build((int X, int Y) at, Guid owner)
        {
            this.Place((at.X, at.Y), StructureKind.WoodBed, owner, 0);
            this.Place((at.X, at.Y + 1), StructureKind.WoodBed, owner, 1);
        }

        public void Wall((int X, int Y) at) => this.World.Chunks.Buildings.ForcePlaceStructure(this.SpawnX + at.X, this.SpawnY + at.Y, StructureKind.StoneWall);

        public void Remove((int X, int Y) at)
        {
            this.World.Chunks.Buildings.TryDemolishStructure(this.SpawnX + at.X, this.SpawnY + at.Y).Should().BeTrue();
            _ = this.World.Chunks.Buildings.TryDemolishStructure(this.SpawnX + at.X, this.SpawnY + at.Y + 1);
        }

        public void SleepBeside(ulong connectionId, (int X, int Y) bed)
        {
            this.MoveTo(connectionId, (bed.X - 1, bed.Y));
            this.World.TrySetResting(connectionId, rest: true).Should().Be(OpStatus.Ok);
            this.Player(connectionId).RestBedTileX.Should().BeInRange(this.SpawnX + bed.X, this.SpawnX + bed.X);
            this.World.TrySetResting(connectionId, rest: false).Should().Be(OpStatus.Ok);
            this.Step(1);
        }

        public async Task<WorldTransferOutcome> AskRecallAsync(ulong connectionId, Guid owner)
        {
            if (!this.World.Chunks.Buildings.TryGetStructure(this.SpawnX + s_stone.X, this.SpawnY + s_stone.Y, out _))
            {
                this.Place(s_stone, StructureKind.Waystone, owner, 0);
            }

            this.MoveTo(connectionId, (s_stone.X, s_stone.Y + 1));
            this.Rest(connectionId);
            WorldTransferOutcome outcome = await this.Directory.JourneyAsync(
                connectionId, WorldPortalTargets.WaystoneHome, this.SpawnX + s_stone.X, this.SpawnY + s_stone.Y).ConfigureAwait(true);
            outcome.Status.Should().Be(OpStatus.Ok);
            return outcome;
        }

        /// <summary>Travels home and answers the tile of arrival, counted from the spawn.</summary>
        public async Task<(int X, int Y)> RecallAsync(ulong connectionId, Guid owner)
        {
            WorldTransferOutcome outcome = await this.AskRecallAsync(connectionId, owner).ConfigureAwait(true);
            outcome.WorldId.Should().Be("overworld");
            return ((int)MathF.Floor(outcome.PositionX / Tile) - this.SpawnX, (int)MathF.Floor(outcome.PositionY / Tile) - this.SpawnY);
        }

        // These tests ask where home is, not how soon the road may be taken again (ADR-187 D4).
        private void Rest(ulong connectionId) =>
            this.World.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>()
                .GetOrAdd(this.Player(connectionId).Entity, static () => new StatusEffectBuffer())
                .ResetForReuse();

        public void ShouldBeBeside((int X, int Y) tile, (int X, int Y) bed)
        {
            Math.Abs(tile.X - bed.X).Should().BeLessThanOrEqualTo(1, "arrived on {0}, the bed stands on {1}", tile, bed);
            (tile.Y - bed.Y).Should().BeInRange(-1, 2, "arrived on {0}, the bed stands on {1}", tile, bed);
            this.World.Chunks.Buildings.TryGetStructure(this.SpawnX + tile.X, this.SpawnY + tile.Y, out _)
                .Should().BeFalse("nobody arrives inside the furniture");
        }

        public Vector2 Position(ulong connectionId) =>
            this.World.Simulation.Entities.GetTransform(this.Player(connectionId).Entity).Position;

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public void Dispose()
        {
        }

        private PlayerState Player(ulong connectionId)
        {
            this.World.Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        private void MoveTo(ulong connectionId, (int X, int Y) tile) =>
            this.World.Simulation.Entities.SetTransform(
                this.Player(connectionId).Entity,
                new Transform2D(new Vector2((this.SpawnX + tile.X + 0.5f) * Tile, (this.SpawnY + tile.Y + 0.5f) * Tile)));

        private void Place((int X, int Y) at, StructureKind kind, Guid owner, byte offsetY)
        {
            int x = this.SpawnX + at.X;
            int y = this.SpawnY + at.Y;
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, kind);
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
            delta!.Buildings.SetStructureRecord(
                Chunk2D.ToLocalCoord(x),
                Chunk2D.ToLocalCoord(y),
                new StructureRecord(StructureOwners.OwnerIdOf(owner), 0, offsetY, StructureRotation.North, StructureKind.None));
            this.World.Chunks.ImportDelta(delta).Should().BeTrue();
        }
    }
}
