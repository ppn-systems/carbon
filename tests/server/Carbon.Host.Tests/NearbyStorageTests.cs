// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Enchanting;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Crafting, building and quick stack from chests nearby (ADR-123).</summary>
public sealed class NearbyStorageTests
{
    private const ulong Owner = 901UL;
    private const ulong Guest = 902UL;
    private const ushort Plank = 1;
    private const ushort Axe = 3;
    private const int BagSlot = 9;

    [Fact]
    public async Task Craft_TakesFromTheBagFirst_ThenTheNearestChest()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 1)).ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 5), (f.Rope, 1));
        f.PlaceChest(-3, 0, (f.Log, 5));

        f.World.TryCraftRecipe(Owner, Axe, 1).Should().Be(OpStatus.Ok);

        f.Count(Owner, f.Log).Should().Be(0);
        f.Count(Owner, f.Id("wood_axe")).Should().Be(1);
        f.InChest(2, 0, f.Log).Should().Be(3, "the bag paid one log and the nearer chest the other two");
        f.InChest(2, 0, f.Rope).Should().Be(0);
        f.InChest(-3, 0, f.Log).Should().Be(5);
    }

    [Fact]
    public async Task Craft_WhenTheBagPaysAll_LeavesTheChestsAlone()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 2)).ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 5));

        f.World.TryCraftRecipe(Owner, Plank, 2).Should().Be(OpStatus.Ok);

        f.InChest(2, 0, f.Log).Should().Be(5);
    }

    [Fact]
    public async Task Craft_AnEnchantedPieceInTheBag_StaysThere_AndTheChestPays()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint lantern = f.Id("iron_lantern");
        ItemSlot enchanted = new(lantern, 1, Enchantments: new ItemEnchantments(0x0101UL, 1));
        await f.EnterAsync(Owner, "Owner", (BagSlot + 1, f.Id("ectoplasm"), 2), (BagSlot + 2, f.Id("mana_crystal"), 2)).ConfigureAwait(true);
        f.Give(Owner, BagSlot, enchanted);
        f.PlaceChest(2, 0, (lantern, 1));
        f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y, StructureKind.AlchemyBench);
        f.World.ItemRules.RecipeCatalog.TryGetByCode("craft_soul_lantern", out CraftingRecipe? recipe).Should().BeTrue();

        f.World.TryCraftRecipe(Owner, (ushort)recipe!.Id, 1).Should().Be(OpStatus.Ok);

        f.InChest(2, 0, lantern).Should().Be(0);
        f.Count(Owner, lantern).Should().Be(1, "the enchanted lantern is never an ingredient");
        f.Count(Owner, f.Id("soul_lantern")).Should().Be(1);
    }

    [Fact]
    public async Task Craft_ChestsAtTheSameDistance_AreDrawnByCoordinates()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.PlaceChest(3, 0, (f.Log, 2));
        f.PlaceChest(-3, 0, (f.Log, 2));

        f.World.TryCraftRecipe(Owner, Plank, 1).Should().Be(OpStatus.Ok);

        f.InChest(-3, 0, f.Log).Should().Be(1);
        f.InChest(3, 0, f.Log).Should().Be(2);
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public async Task Craft_ReachesEightTiles(int distance, bool reached)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.PlaceChest(distance, distance, (f.Log, 1));

        (f.World.TryCraftRecipe(Owner, Plank, 1) == OpStatus.Ok).Should().Be(reached);
        f.InChest(distance, distance, f.Log).Should().Be(reached ? 0 : 1);
    }

    [Theory]
    [InlineData("village")]
    [InlineData("stranger")]
    [InlineData("crypt")]
    public async Task Craft_NeverDrawsFromAChestThePlayerMayNotUse(string kind)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 4));
        if (kind == "crypt")
        {
            f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 2, f.Y, StructureKind.CryptChest);
        }
        else
        {
            f.SetOwner(2, 0, kind == "village" ? StructureOwners.Village : StructureOwners.OwnerIdOf(Guid.NewGuid()));
        }

        f.World.TryCraftRecipe(Owner, Plank, 1).Should().NotBe(OpStatus.Ok);

        f.InChest(2, 0, f.Log).Should().Be(4);
        f.Count(Owner, f.Id("wood_plank")).Should().Be(0);
    }

    [Fact]
    public async Task Craft_AChestAnotherPlayerHasOpen_IsLeftAlone_WithItsOtherHalf()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        await f.EnterAsync(Guest, "Guest").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 4));
        f.PlaceChest(3, 0, (f.Log, 4));
        await f.OpenAsync(Guest, 2, 0).ConfigureAwait(true);

        f.World.TryCraftRecipe(Owner, Plank, 1).Should().NotBe(OpStatus.Ok);
        f.InChest(2, 0, f.Log).Should().Be(4);
        f.InChest(3, 0, f.Log).Should().Be(4);

        f.World.TryCraftRecipe(Guest, Plank, 1).Should().Be(OpStatus.Ok, "the one who has it open may draw from it");
    }

    [Theory]
    [InlineData(12, true, true)]
    [InlineData(16, true, true)]
    [InlineData(17, true, false)]
    [InlineData(12, false, false)]
    public async Task Craft_AStoreroomChestServesWithinSixteenTiles(int distance, bool storeroom, bool reached)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.Room(distance - 1, -1, 3, 3);
        f.PlaceChest(distance, 0, (f.Log, 1));
        if (storeroom)
        {
            f.PlaceChest(distance, 1);
        }

        (f.World.TryCraftRecipe(Owner, Plank, 1) == OpStatus.Ok).Should().Be(reached);
    }

    [Theory]
    [InlineData("damaged")]
    [InlineData("forged")]
    [InlineData("enchanted")]
    [InlineData("socketed")]
    [InlineData("identified")]
    public async Task Totals_CountOnlyPlainStacks(string what)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        ushort sword = (ushort)f.Id("wood_sword");
        float full = f.Economy.ItemRules.Items.TryGet(sword, out ItemArchetype? def) ? def.MaxDurability : 0f;
        StoredItemSlot plain = new(sword, 1, 0UL, full, 0, 0f, 0UL, 0);
        StoredItemSlot other = what switch
        {
            "damaged" => plain with { Durability = full - 1f },
            "forged" => plain with { UpgradeLevel = 1 },
            "enchanted" => plain with { EnchantLines = 0x0101UL, EnchantCount = 1 },
            "socketed" => plain with { Sockets = 1 },
            _ => plain with { InstanceId = 1UL },
        };
        f.PlaceChest(2, 0);
        f.PutSlot(2, 0, 0, plain);
        f.PutSlot(2, 0, 1, other);

        await f.WatchAsync(Owner, watch: true).ConfigureAwait(true);

        f.Sink.NearbyStorages.Should().ContainSingle().Which.Items.Select(static i => i.Total).Should().Equal(1);
    }

    [Fact]
    public async Task Craft_WithAFullBag_TakesNothing()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        (int, uint, int)[] stones = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Select(i => (i, f.Id("wood_sword"), 1))];
        await f.EnterAsync(Owner, "Owner", stones).ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 4));

        f.World.TryCraftRecipe(Owner, Plank, 1).Should().NotBe(OpStatus.Ok);

        f.InChest(2, 0, f.Log).Should().Be(4);
    }

    [Fact]
    public async Task Craft_TwoPlayersOnTheSameTick_ShareWhatTheChestHolds()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        await f.EnterAsync(Guest, "Guest").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 1));

        Task<WorldMutationOutcome> first = f.World.SubmitCraftRecipeAsync(Owner, Plank, 1).AsTask();
        Task<WorldMutationOutcome> second = f.World.SubmitCraftRecipeAsync(Guest, Plank, 1).AsTask();
        f.Step(1);
        OpStatus[] outcomes = [(await first.ConfigureAwait(true)).Status, (await second.ConfigureAwait(true)).Status];

        outcomes.Count(s => s == OpStatus.Ok).Should().Be(1);
        (f.Count(Owner, f.Id("wood_plank")) + f.Count(Guest, f.Id("wood_plank"))).Should().Be(2);
        f.InChest(2, 0, f.Log).Should().Be(0);
    }

    [Fact]
    public async Task Craft_WhileTheBagIsLocked_TakesNothingFromTheChests()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        await f.EnterAsync(Guest, "Guest").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 4));
        await f.OpenTradeAsync(Owner, Guest).ConfigureAwait(true);

        // The synchronous form skips the queue's own refusal, as a lock the queue does not know of would.
        f.World.TryCraftRecipe(Owner, Plank, 1).Should().NotBe(OpStatus.Ok);

        f.InChest(2, 0, f.Log).Should().Be(4);
    }

    [Fact]
    public async Task Build_PaysFromTheBag_ThenFromTheChests()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 1)).ConfigureAwait(true);
        f.PlaceChest(-2, 0, (f.Log, 10));

        f.World.TryPlaceStructure(Owner, f.X + 2, f.Y, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
        f.Step(2);

        f.Count(Owner, f.Log).Should().Be(0);
        f.InChest(-2, 0, f.Log).Should().Be(8, "a wall costs three logs");
    }

    [Fact]
    public async Task Build_WhileTrading_TakesNothing()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 1)).ConfigureAwait(true);
        await f.EnterAsync(Guest, "Guest").ConfigureAwait(true);
        f.PlaceChest(-2, 0, (f.Log, 10));
        await f.OpenTradeAsync(Owner, Guest).ConfigureAwait(true);

        f.World.TryPlaceStructure(Owner, f.X + 2, f.Y, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
        f.Step(2);

        f.Count(Owner, f.Log).Should().Be(1);
        f.InChest(-2, 0, f.Log).Should().Be(10);
    }

    [Fact]
    public async Task Totals_AreSentOnWatch_ThenOnChange_AtMostTwiceASecond()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 4), (f.Rope, 2));
        f.PlaceChest(3, 0, (f.Log, 6));

        await f.WatchAsync(Owner, watch: true).ConfigureAwait(true);

        (ulong _, NearbyItemWire[] items) = f.Sink.NearbyStorages.Should().ContainSingle().Subject;
        items.Select(static i => (i.ItemId, i.Total)).Should().BeEquivalentTo([((ushort)f.Log, 10), ((ushort)f.Rope, 2)]);

        f.Step(60);
        f.Sink.NearbyStorages.Should().HaveCount(1, "nothing changed");

        f.PutSlot(2, 0, 0, new StoredItemSlot((ushort)f.Log, 5, 0UL, 0f, 0, 0f, 0UL, 0));
        f.Step(15);
        f.Sink.NearbyStorages.Should().HaveCount(2);
        f.PutSlot(2, 0, 0, new StoredItemSlot((ushort)f.Log, 7, 0UL, 0f, 0, 0f, 0UL, 0));
        f.Step(14);
        f.Sink.NearbyStorages.Should().HaveCount(2, "half a second has not passed since the last send");
        f.Step(1);
        f.Sink.NearbyStorages.Should().HaveCount(3);

        await f.WatchAsync(Owner, watch: false).ConfigureAwait(true);
        f.PutSlot(2, 0, 0, StoredItemSlot.Empty);
        f.Step(60);
        f.Sink.NearbyStorages.Should().HaveCount(3);
    }

    [Fact]
    public async Task QuickStack_MovesOnlyWhatAChestAlreadyHolds_AndSaysHowMany()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (0, f.Log, 2), (BagSlot, f.Log, 3), (BagSlot + 1, f.Log, 4), (BagSlot + 2, f.Rope, 5)).ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 1));
        f.PlaceChest(3, 3);

        (await f.QuickStackAsync(Owner, 1UL << (BagSlot + 1)).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.QuickStacks.Should().ContainSingle().Which.Moved.Should().Be(3);
        f.InChest(2, 0, f.Log).Should().Be(4);
        f.InChest(3, 3, f.Rope).Should().Be(0);
        f.Count(Owner, f.Log).Should().Be(6, "the hotbar and the excluded slot keep theirs");
        f.Count(Owner, f.Rope).Should().Be(5);
    }

    [Fact]
    public async Task QuickStack_IntoAStrangersChest_MovesNothing()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 3)).ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 1));
        f.SetOwner(2, 0, StructureOwners.OwnerIdOf(Guid.NewGuid()));

        (await f.QuickStackAsync(Owner, 0UL).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.QuickStacks.Should().ContainSingle().Which.Moved.Should().Be(0);
        f.InChest(2, 0, f.Log).Should().Be(1);
        f.Count(Owner, f.Log).Should().Be(3);
    }

    [Fact]
    public async Task QuickStack_WhileTrading_IsRefused()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 3)).ConfigureAwait(true);
        await f.EnterAsync(Guest, "Guest").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 1));
        await f.OpenTradeAsync(Owner, Guest).ConfigureAwait(true);

        (await f.QuickStackAsync(Owner, 0UL).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);

        f.InChest(2, 0, f.Log).Should().Be(1);
        f.Count(Owner, f.Log).Should().Be(3);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    public async Task QuickStack_IntoADoubleChestWithAFullHalf_UsesTheEmptyHalf(int full, int empty)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner", (BagSlot, f.Log, 3)).ConfigureAwait(true);
        int max = f.Economy.ItemRules.GetMaxStackSize((ushort)f.Log);
        f.PlaceChest(full, 0, [.. Enumerable.Repeat((f.Log, max), ChestState.SlotCount)]);
        f.PlaceChest(empty, 0);

        (await f.QuickStackAsync(Owner, 0UL).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.QuickStacks.Should().ContainSingle().Which.Moved.Should().Be(3);
        f.InChest(empty, 0, f.Log).Should().Be(3);
        f.InChest(full, 0, f.Log).Should().Be(max * ChestState.SlotCount);
        f.Count(Owner, f.Log).Should().Be(0);
    }

    [Fact]
    public async Task Craft_FromOneHalfOfADoubleChest_RefreshesTheWindowOpenOnTheOther()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.PlaceChest(2, 0, (f.Log, 4));
        f.PlaceChest(3, 0);
        await f.OpenAsync(Owner, 3, 0).ConfigureAwait(true);
        f.Step(1);
        f.Sink.ChestStatuses.Clear();

        f.World.TryCraftRecipe(Owner, Plank, 1).Should().Be(OpStatus.Ok);
        f.Step(1);

        f.Sink.ChestStatuses.Should().ContainSingle().Which.Status.TileX.Should().Be(f.X + 3);
    }

    [Theory]
    [InlineData(StorageWatchPurpose.Crafting, 1)]
    [InlineData(StorageWatchPurpose.Building, 0)]
    public async Task Totals_MeasureAStoreroomFromTheStationForCrafting_AndFromThePlayerForBuilding(StorageWatchPurpose purpose, int entries)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(Owner, "Owner").ConfigureAwait(true);
        f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 3, f.Y, StructureKind.Workbench);
        f.Room(17, -1, 3, 3);
        f.PlaceChest(18, 0, (f.Log, 1));
        f.PlaceChest(18, 1);

        await f.WatchAsync(Owner, watch: true, purpose).ConfigureAwait(true);

        f.Sink.NearbyStorages.Should().ContainSingle().Which.Items.Should().HaveCount(entries);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly PersistenceStores _stores;
        private readonly Dictionary<ulong, ulong> _networkIds = [];

        private Fixture(TestDatabase database, PersistenceStores stores)
        {
            _database = database;
            _stores = stores;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                ChunkDeltaStore = stores.ChunkDeltas,
                CharacterStore = database.Characters,
                WorldRows = new InMemoryWorldRowsStore(characters: database.Characters, chunks: stores.ChunkDeltas),
                Economy = this.Economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

        public AuthoritativeWorld World { get; }

        public int X => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);

        public int Y => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);

        public uint Log => this.Id("wood_log");

        public uint Rope => this.Id("rope");

        public uint Id(string code) => this.Economy.Items.ResolveId(code);

        public static async Task<Fixture> CreateAsync()
        {
            TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
            Fixture fixture = new(database, await database.OpenWithSchemaAsync().ConfigureAwait(true));
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);

            // Flat empty ground around the spawn, so nothing of the world stands between the player and a chest.
            for (int dy = -20; dy <= 20; dy++)
            {
                for (int dx = -20; dx <= 20; dx++)
                {
                    fixture.World.Chunks.Buildings.ForcePlaceStructure(fixture.X + dx, fixture.Y + dy, StructureKind.None);
                }
            }

            return fixture;
        }

        public async Task EnterAsync(ulong connection, string name, params (int Slot, uint Item, int Quantity)[] items)
        {
            Guid account = Guid.NewGuid();
            string login = "n" + account.ToString("N")[..20];
            (await _database.Accounts.TryCreateAsync(new AccountRecord(account, login, login.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false))
                .ConfigureAwait(true)).Should().BeTrue();
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((int slot, uint item, int quantity) in items)
            {
                bag.SetSlot(slot, new ItemSlot(item, quantity));
            }

            CharacterRecord record = new(
                Guid.NewGuid(), account, name, 100UL, default,
                this.World.DefaultSpawnWorldPosition.X, this.World.DefaultSpawnWorldPosition.Y,
                100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart, Gold: 1000L);
            (await _database.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            EnterWorldOutcome outcome = this.World.TryEnterWorld(connection, record);
            outcome.Status.Should().Be(OpStatus.Ok);
            _networkIds[connection] = outcome.PlayerNetworkId;
            this.Step(4);
        }

        /// <summary>Puts one exact stack in a slot of the player's bag.</summary>
        public void Give(ulong connection, int slot, ItemSlot stack)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            state!.Inventory.SetSlot(slot, in stack);
        }

        /// <summary>An ownerless wooden chest at an offset from the spawn tile.</summary>
        public void PlaceChest(int dx, int dy, params (uint Item, int Quantity)[] items)
        {
            int x = this.X + dx;
            int y = this.Y + dy;
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodChest);
            StoredItemSlot[] slots = [.. items.Select(i => new StoredItemSlot((ushort)i.Item, i.Quantity, 0UL, 0f, 0, 0f, 0UL, 0))];
            this.World.ChestContents.SeedLootIfEmptyLocked(x, y, slots);
        }

        public void PutSlot(int dx, int dy, int slot, StoredItemSlot item)
        {
            ChunkDelta delta = this.Delta(dx, dy);
            int localX = Chunk2D.ToLocalCoord(this.X + dx);
            int localY = Chunk2D.ToLocalCoord(this.Y + dy);
            ChestState chest = delta.Contents.TryGetChest(localX, localY, out ChestState? existing) && existing is not null ? existing.Clone() : new ChestState();
            chest.SetSlot(slot, in item);
            delta.Contents.SetChest(localX, localY, chest);

            // Stocks the chest for the server, as a transfer would.
            this.World.ChestContents.RebuildLocked();
        }

        public int InChest(int dx, int dy, uint item) =>
            this.Delta(dx, dy).Contents.TryGetChest(Chunk2D.ToLocalCoord(this.X + dx), Chunk2D.ToLocalCoord(this.Y + dy), out ChestState? chest) && chest is not null
                ? chest.Slots.ToArray().Where(s => s.ItemId == item).Sum(s => s.Quantity)
                : 0;

        public void SetOwner(int dx, int dy, ulong owner)
        {
            ChunkDelta delta = this.Delta(dx, dy);
            delta.Buildings.SetStructureRecord(
                Chunk2D.ToLocalCoord(this.X + dx),
                Chunk2D.ToLocalCoord(this.Y + dy),
                new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
            this.World.Chunks.ImportDelta(delta);
        }

        /// <summary>Walls around a <paramref name="width"/> by <paramref name="height"/> interior whose first tile is at the offset.</summary>
        public void Room(int dx, int dy, int width, int height)
        {
            for (int y = -1; y <= height; y++)
            {
                for (int x = -1; x <= width; x++)
                {
                    if (x == -1 || y == -1 || x == width || y == height)
                    {
                        this.World.Chunks.Buildings.ForcePlaceStructure(this.X + dx + x, this.Y + dy + y, StructureKind.WoodWall);
                    }
                }
            }
        }

        public int Count(ulong connection, uint item)
        {
            List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
            this.World.TryGetInventorySnapshot(connection, slots).Should().BeTrue();
            return slots.Where(s => !s.Slot.IsEmpty && s.Slot.ItemId == item).Sum(s => s.Slot.Quantity);
        }

        public async Task OpenAsync(ulong connection, int dx, int dy) =>
            (await this.PumpAsync(this.World.Storage.SubmitChestOpenAsync(connection, this.X + dx, this.Y + dy, open: true)).ConfigureAwait(true))
                .Should().Be(OpStatus.Ok);

        public async Task WatchAsync(ulong connection, bool watch, StorageWatchPurpose purpose = StorageWatchPurpose.Crafting) =>
            (await this.PumpAsync(this.World.Storage.SubmitStorageWatchAsync(connection, watch ? purpose : StorageWatchPurpose.None)).ConfigureAwait(true))
                .Should().Be(OpStatus.Ok);

        public Task<OpStatus> QuickStackAsync(ulong connection, ulong excluded) =>
            this.PumpAsync(this.World.Storage.SubmitQuickStackAsync(connection, excluded));

        public async Task OpenTradeAsync(ulong from, ulong to)
        {
            (await this.PumpAsync(this.World.PlayerTrade.SubmitTradeRequestAsync(from, _networkIds[to])).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
            (await this.PumpAsync(this.World.PlayerTrade.SubmitTradeRespondAsync(to, _networkIds[from], accept: true)).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public void Dispose()
        {
            _stores.Dispose();
            _database.Dispose();
        }

        private async Task<OpStatus> PumpAsync(ValueTask<WorldMutationOutcome> pending)
        {
            Task<WorldMutationOutcome> task = pending.AsTask();
            this.Step(1);
            return (await task.ConfigureAwait(true)).Status;
        }

        private ChunkDelta Delta(int dx, int dy)
        {
            int chunkX = Chunk2D.ToChunkCoord(this.X + dx);
            int chunkY = Chunk2D.ToChunkCoord(this.Y + dy);
            _ = this.World.Chunks.Chunks.GetOrCreate(chunkX, chunkY);
            this.World.Chunks.TryGetDelta(chunkX, chunkY, out ChunkDelta? delta).Should().BeTrue();
            return delta!;
        }
    }
}
