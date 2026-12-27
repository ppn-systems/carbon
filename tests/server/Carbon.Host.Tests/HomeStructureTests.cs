// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Smelting;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>
/// What stands in a home: an owned furnace is used like a chest (ADR-072 D5), the door key does what the prompt says, a
/// door that opened by itself is closed after a restart, and a kit in the hand is placed turned without a hammer.
/// </summary>
public sealed class HomeStructureTests
{
    private const ulong OwnerConn = 1071UL;
    private const ulong GuestConn = 1072UL;
    private const ushort OreSlot = 9;

    private static readonly Guid s_owner = Guid.Parse("10700000-0000-0000-0000-000000000001");
    private static readonly Guid s_guest = Guid.Parse("10700000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Furnace_Owned_RefusesAStrangerAndServesTheOwnerAndATrustedFriend()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        f.PlaceFurnace(f.X + 1, f.Y, StructureOwners.OwnerIdOf(s_owner));
        f.Enter(OwnerConn, s_owner, "Owner");
        f.Enter(GuestConn, s_guest, "Guest");
        f.Put(OwnerConn, f.X + 1, f.Y, quantity: 2).Should().Be(OpStatus.Ok);

        f.Open(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Forbidden, "a stranger is refused, as at the chest beside it");
        f.Take(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Forbidden);
        f.Put(GuestConn, f.X + 1, f.Y, quantity: 1).Should().Be(OpStatus.Forbidden);
        f.Furnace(f.X + 1, f.Y).InputCount.Should().Be(2, "a refused transfer moves nothing");

        f.World.TryUpdateBuildPermission(OwnerConn, "Guest", allow: true).Should().Be(OpStatus.Ok);
        f.Open(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Ok);
        f.Take(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Ok);
        f.Furnace(f.X + 1, f.Y).InputCount.Should().Be(0);
    }

    [Fact]
    public async Task Furnace_RightTakenBackWithTheWindowOpen_EndsThePushesAndTheTransfers()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        f.PlaceFurnace(f.X + 1, f.Y, StructureOwners.OwnerIdOf(s_owner));
        f.Enter(OwnerConn, s_owner, "Owner");
        f.Enter(GuestConn, s_guest, "Guest");
        f.World.TryUpdateBuildPermission(OwnerConn, "Guest", allow: true).Should().Be(OpStatus.Ok);
        f.Open(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Ok);
        f.World.TryUpdateBuildPermission(OwnerConn, "Guest", allow: false).Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();
        f.Sink.FurnaceStatuses.Clear();

        f.Put(OwnerConn, f.X + 1, f.Y, quantity: 2).Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();

        f.Sink.FurnaceStatuses.Should().NotContain(x => x.ConnectionId == GuestConn, "the friend's right was taken back");
        f.Sink.FurnaceStatuses.Should().Contain(x => x.ConnectionId == OwnerConn);
        f.Take(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Forbidden);
    }

    [Theory]
    [InlineData(StructureOwners.Village)]
    [InlineData(0UL)]
    public async Task Furnace_OfAVillageOrNobody_IsOpenToAll(ulong owner)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        f.PlaceFurnace(f.X + 1, f.Y, owner);
        f.Enter(GuestConn, s_guest, "Guest");

        f.Open(GuestConn, f.X + 1, f.Y).Should().Be(OpStatus.Ok);
        f.Put(GuestConn, f.X + 1, f.Y, quantity: 1).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task DoorKey_ADoorThatOpenedByItself_IsClosedAndStaysClosed_ThenIsHeldOpen()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        f.World.Chunks.Buildings.ForcePlaceStructure(f.X, f.Y + 1, StructureKind.WoodDoor);
        f.Enter(OwnerConn, s_owner, "Owner");
        f.Door(f.X, f.Y + 1).Should().Be(DoorState.Open, "it opens for whoever walks up");

        f.World.TryToggleDoor(OwnerConn, f.X, f.Y + 1).Status.Should().Be(OpStatus.Ok);

        f.Door(f.X, f.Y + 1).Should().Be(DoorState.Closed, "the prompt said Close door");
        f.World.StepFixedTick();
        f.Door(f.X, f.Y + 1).Should().Be(DoorState.Closed, "a door closed by hand does not open again at once");
        f.World.TryToggleDoor(OwnerConn, f.X, f.Y + 1).Status.Should().Be(OpStatus.Ok);
        f.Door(f.X, f.Y + 1).Should().Be(DoorState.HoldOpen);
    }

    [Theory]
    [OnEachProvider]
    public async Task Restart_ClosesADoorThatOpenedByItself_AndKeepsAHeldDoorAndALitFurnace(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        int x;
        int y;
        using (Fixture f = await Fixture.CreateAsync(database).ConfigureAwait(true))
        {
            x = f.X;
            y = f.Y;
            f.World.Chunks.Buildings.ForcePlaceStructure(x, y + 1, StructureKind.WoodDoor);
            f.World.Chunks.Buildings.ForcePlaceStructure(x + 3, y, StructureKind.WoodDoor);
            f.PlaceFurnace(x - 2, y, 0UL);
            f.LoadFurnace(x - 2, y);
            f.Enter(OwnerConn, s_owner, "Owner");
            f.World.TryToggleDoor(OwnerConn, x + 3, y).Status.Should().Be(OpStatus.Ok);
            f.World.StepFixedTick();
            f.Door(x, y + 1).Should().Be(DoorState.Open);
            f.Door(x + 3, y).Should().Be(DoorState.HoldOpen);
            f.Door(x - 2, y).Should().Be(DoorState.Open, "the furnace is lit");

            await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        using Fixture reloaded = await Fixture.CreateAsync(database).ConfigureAwait(true);

        reloaded.Door(x, y + 1).Should().Be(DoorState.Closed, "its closing timer did not survive the restart");
        reloaded.Door(x + 3, y).Should().Be(DoorState.HoldOpen);
        reloaded.Door(x - 2, y).Should().Be(DoorState.Open, "a lit furnace stays lit");
    }

    [Fact]
    public async Task PlaceStructure_TurnedKitInTheHand_NeedsNoHammer()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint kit = f.Economy.Items.ResolveId("kumquat_tree");
        f.Economy.Items.TryGet(kit, out ItemCatalogEntry? entry).Should().BeTrue();
        StructureKind type = (StructureKind)entry!.PlaceableStructureType;
        f.Enter(OwnerConn, s_owner, "Owner", new ItemSlot(kit, 1));

        f.World.TryPlaceStructure(OwnerConn, f.X + 2, f.Y, StructureKind.WoodWall, StructureRotation.North, requireBuildTool: true)
            .Status.Should().Be(OpStatus.Forbidden, "the kit is a tool for its own piece only");
        f.World.TryPlaceStructure(OwnerConn, f.X + 2, f.Y, type, StructureRotation.East, requireBuildTool: true)
            .Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task PlaceStructure_KitInTheHandBehindAWall_PlacesAsThePrimaryActionDid()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint kit = f.Economy.Items.ResolveId("kumquat_tree");
        f.Economy.Items.TryGet(kit, out ItemCatalogEntry? entry).Should().BeTrue();
        StructureKind type = (StructureKind)entry!.PlaceableStructureType;
        for (int y = f.Y - 3; y <= f.Y + 3; y++)
        {
            f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, y, StructureKind.StoneWall);
        }

        f.Enter(OwnerConn, s_owner, "Owner", new ItemSlot(kit, 1));

        f.World.TryPlaceStructure(OwnerConn, f.X + 2, f.Y, type, StructureRotation.North, requireBuildTool: true)
            .Status.Should().Be(OpStatus.Ok, "a click with the kit never asked for sight");
        f.World.TryPlaceStructure(OwnerConn, f.X + 2, f.Y + 1, StructureKind.WoodWall, StructureRotation.North)
            .Status.Should().Be(OpStatus.OutOfRange, "the palette still does");
    }

    [Fact]
    public async Task PlaceStructureBatch_KitInTheHand_NeedsNoHammer()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint kit = f.Economy.Items.ResolveId("kumquat_tree");
        f.Economy.Items.TryGet(kit, out ItemCatalogEntry? entry).Should().BeTrue();
        StructureKind type = (StructureKind)entry!.PlaceableStructureType;
        f.Enter(OwnerConn, s_owner, "Owner", new ItemSlot(kit, 1));

        f.World.TryPlaceStructureBatch(OwnerConn, [(f.X + 2, f.Y)], type, StructureRotation.North, requireBuildTool: true)
            .Status.Should().Be(OpStatus.Ok);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly PersistenceStores _stores;
        private readonly bool _ownsDb;

        private Fixture(TestDatabase database, bool ownsDb, PersistenceStores stores, GameEconomy economy)
        {
            _database = database;
            _ownsDb = ownsDb;
            _stores = stores;
            this.Economy = economy;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                ChunkDeltaStore = stores.ChunkDeltas,
                CharacterStore = database.Characters,
                WorldRows = new InMemoryWorldRowsStore(characters: database.Characters, chunks: stores.ChunkDeltas),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public GameEconomy Economy { get; }

        public AuthoritativeWorld World { get; }

        public int X => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);

        public int Y => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);

        public static async Task<Fixture> CreateAsync(TestDatabase? database = null)
        {
            bool owns = database is null;
            database ??= TestDatabase.Create(DatabaseProvider.Sqlite);
            PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(database, owns, stores, economy);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            return fixture;
        }

        public void Enter(ulong connectionId, Guid characterId, string name, ItemSlot held = default)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            if (!held.IsEmpty)
            {
                bag.SetSlot(0, held);
            }

            bag.SetSlot(OreSlot, new ItemSlot(this.Economy.Items.ResolveId("copper_ore"), 5));
            CharacterRecord record = new(
                characterId,
                Guid.NewGuid(),
                name,
                1,
                default,
                this.World.DefaultSpawnWorldPosition.X,
                this.World.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                SelectedHotbarSlot: 0,
                InventoryBinaryCodec.Serialize(bag),
                DateTimeOffset.UnixEpoch);
            this.World.TryEnterWorld(connectionId, record).Status.Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
        }

        public void PlaceFurnace(int x, int y, ulong owner)
        {
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);
            ChunkDelta delta = this.Delta(x, y);
            delta.Buildings.SetStructureRecord(
                Chunk2D.ToLocalCoord(x),
                Chunk2D.ToLocalCoord(y),
                new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
            this.World.Chunks.ImportDelta(delta);
        }

        public void LoadFurnace(int x, int y)
        {
            FurnaceState loaded = new()
            {
                InputItemId = (ushort)this.Economy.Items.ResolveId("copper_ore"),
                InputCount = 20,
                FuelItemId = (ushort)this.Economy.Items.ResolveId("coal"),
                FuelCount = 5,
            };
            this.Delta(x, y).Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
            this.World.FurnaceRebuild.RebuildLocked();
        }

        public OpStatus Open(ulong connectionId, int x, int y) => this.World.FurnaceWatchers.Open(connectionId, x, y, open: true);

        public OpStatus Put(ulong connectionId, int x, int y, ushort quantity) =>
            this.World.FurnaceHand.TransferLocked(
                connectionId, x, y, FurnaceSlot.Input, take: false, OreSlot, quantity, (ushort)this.Economy.Items.ResolveId("copper_ore"));

        public OpStatus Take(ulong connectionId, int x, int y) =>
            this.World.FurnaceHand.TransferLocked(
                connectionId, x, y, FurnaceSlot.Input, take: true, 0, 0, (ushort)this.Economy.Items.ResolveId("copper_ore"));

        public FurnaceState Furnace(int x, int y)
        {
            _ = this.Delta(x, y).Contents.TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out FurnaceState furnace);
            return furnace;
        }

        public DoorState Door(int x, int y)
        {
            this.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile).Should().BeTrue();
            return tile.DoorState;
        }

        private ChunkDelta Delta(int x, int y)
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
            return delta!;
        }

        public void Dispose()
        {
            _stores.Dispose();
            if (_ownsDb)
            {
                _database.Dispose();
            }
        }
    }
}
