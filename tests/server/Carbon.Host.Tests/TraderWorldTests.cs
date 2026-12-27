// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Traders;
using Carbon.Economy;
using Carbon.Economy.Trading;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Serialization;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Commerce;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Progression.Actors;

namespace Carbon.Host.Tests;

/// <summary>Trading with village traders through the real world, persistence included (ADR-025).</summary>
public sealed partial class TraderWorldTests
{
    private const ulong Seed = 1337UL;

    // The persisted gameplay secret pins the rolled stock (ADR-026), as the world seed did before.
    private const ulong TraderWorldSecret = 2026UL;
    private const ulong Conn = 501UL;

    [Theory]
    [OnEachProvider]
    public async Task Merchant_OpenBuySell_ValidatesStockEpochWalletAndRange_AndSalesPersist(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        await SeedGameplaySecretAsync(stores.GameplaySecrets).ConfigureAwait(true);
        ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
        (int fx, int fy) = MerchantFrontTile();

        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = await CreateWorldAsync(stores.GameplaySecrets, stores.ChunkDeltas, database.Characters, stores.TraderStocks, sink, time).ConfigureAwait(true);
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        world.TryEnterWorld(Conn, Character("Buyer", fx, fy, gold: 5_000)).Status.Should().Be(OpStatus.Ok);
        Step(world, 12);
        ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;

        (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
        TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
        stock.Kind.Should().Be(TraderKind.Merchant);
        stock.CanRepair.Should().BeFalse("only the blacksmith repairs");
        stock.ItemIds.IsEmpty.Should().BeFalse();
        stock.SecondsUntilRestock.Should().BeInRange(1, 30 * 60);
        world.Features.Tables.Traders!.TryGet("merchant", out TraderProfile merchantProfile).Should().BeTrue();
        int slot = Enumerable.Range(0, stock.Remaining.Length)
            .First(i => stock.Remaining.Span[i] >= 2 &&
                        stock.UnitPrices.Span[i] >= 4 &&
                        world.Features.Tables.Prices!.GetSellPrice(stock.ItemIds.Span[i], merchantProfile) > 0);
        slot.Should().BeGreaterThanOrEqualTo(0);

        long goldBefore = sink.WalletSyncs.Count > 0 ? sink.WalletSyncs.Last().Gold : 5_000L;
        (await Run(world, BuyLine(world, merchant, stock, slot, 2, stock.Epoch))).Should().Be(OpStatus.Ok);
        ushort boughtItemId = stock.ItemIds.Span[slot];
        sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(goldBefore - (2L * stock.UnitPrices.Span[slot]));
        TraderStockSnapshot after = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
        after.Remaining.Span[slot].Should().Be((ushort)(stock.Remaining.Span[slot] - 2), "stock is limited per restock");
        sink.SlotChanges.Should().Contain(c => c.ConnectionId == Conn && c.ItemId == boughtItemId);

        (await Run(world, BuyLine(world, merchant, stock, slot, (ushort)(after.Remaining.Span[slot] + 1), stock.Epoch)))
            .Should().Be(OpStatus.Conflict, "more than is left cannot be bought");
        (await Run(world, BuyLine(world, merchant, stock, slot, 1, stock.Epoch - 1)))
            .Should().Be(OpStatus.Conflict, "a stale epoch is refused");
        (await Run(world, BuyLine(world, merchant, stock, 99, 1, stock.Epoch))).Should().Be(OpStatus.Invalid);
        (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, 0xDEADUL))).Should().Be(OpStatus.NotFound);

        // Sell what was bought back: the trader pays its specialized buyback price, never more than it charged.
        int sellPrice = after.SellPrices.Span[after.SellItemIds.Span.IndexOf(boughtItemId)];
        sellPrice.Should().BeLessThan(stock.UnitPrices.Span[slot], "buy-then-sell never mints gold");
        ushort bagSlot = sink.SlotChanges.Last(c => c.ConnectionId == Conn && c.ItemId == boughtItemId).SlotIndex;
        long goldMid = sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold;
        (await Run(world, SellLine(world, merchant, after, bagSlot, boughtItemId, 1))).Should().Be(OpStatus.Ok);
        sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(goldMid + sellPrice);

        // A second player far away is out of reach.
        world.TryEnterWorld(Conn + 1, Character("Far", fx + 40, fy + 40, gold: 0)).Status.Should().Be(OpStatus.Ok);
        Step(world, 1);
        (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn + 1, merchant))).Should().Be(OpStatus.OutOfRange);

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        // A restarted server (same clock) remembers the sale: the slot is not refilled mid-epoch.
        RecordingOutboundSink sink2 = new();
        AuthoritativeWorld restarted = await CreateWorldAsync(stores.GameplaySecrets, stores.ChunkDeltas, database.Characters, stores.TraderStocks, sink2, time).ConfigureAwait(true);
        await restarted.InitializeFromStoreAsync().ConfigureAwait(true);
        restarted.TryEnterWorld(Conn, Character("Buyer2", fx, fy, gold: 10)).Status.Should().Be(OpStatus.Ok);
        Step(restarted, 12);
        ulong merchant2 = sink2.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
        (await Run(restarted, restarted.Trade.SubmitTraderOpenAsync(Conn, merchant2))).Should().Be(OpStatus.Ok);
        TraderStockSnapshot reloaded = sink2.TraderStocks.Last().Stock;
        reloaded.Epoch.Should().Be(stock.Epoch);
        reloaded.ItemIds.ToArray().Should().Equal(stock.ItemIds.ToArray(), "stock is derived from (persisted secret, trader, epoch), so a restart with a new boot salt does not reshuffle it");
        reloaded.Remaining.Span[slot].Should().Be(after.Remaining.Span[slot], "sales survive a restart");

        // After the restock the trader is fully stocked again, with a new roll.
        time.Advance(TimeSpan.FromSeconds(reloaded.SecondsUntilRestock));
        (await Run(restarted, restarted.Trade.SubmitTraderOpenAsync(Conn, merchant2))).Should().Be(OpStatus.Ok);
        TraderStockSnapshot restocked = sink2.TraderStocks.Last().Stock;
        restocked.Epoch.Should().Be(stock.Epoch + 1);
        restocked.Remaining.ToArray().Should().Equal(restocked.Stocked.ToArray());
        (await Run(restarted, BuyLine(restarted, merchant2, restocked, 0, 1, restocked.Epoch)))
            .Should().Be(restocked.UnitPrices.Span[0] > 10 ? OpStatus.Conflict : OpStatus.Ok, "a buyer who cannot afford it is refused");
    }

    [Fact]
    public async Task Merchant_PricesConsumablesByTheStageOfThePower_InTheQuoteAndThePurchase()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-bands-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = MerchantFrontTile();
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            world.TryEnterWorld(Conn, Character("Novice", fx, fy, gold: 0)).Status.Should().Be(OpStatus.Ok);
            world.TryEnterWorld(Conn + 1, Character("Veteran", fx, fy, gold: 1_000_000) with { Power = 30_000_000UL }).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;

            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn + 1, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot novice = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            TraderStockSnapshot veteran = sink.TraderStocks.Last(t => t.ConnectionId == Conn + 1).Stock;
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            int slot = Enumerable.Range(0, veteran.ItemIds.Length).First(i =>
                economy.Items.TryGet(veteran.ItemIds.Span[i], out ItemCatalogEntry? item) &&
                item.Category == ItemCategory.Consumable && item.BasePrice >= 4 && veteran.Remaining.Span[i] >= 1);
            int percent = economy.Config.GetConsumablePricePercent(100);
            int quoted = veteran.UnitPrices.Span[slot];
            quoted.Should().BeCloseTo(novice.UnitPrices.Span[slot] * percent / 100, (uint)percent / 50, "the last price band applies at stage 100 and above");

            long total = quoted;
            (await Run(world, world.Trade.SubmitTraderBuyBatchAsync(Conn + 1, merchant, veteran.Epoch, [(byte)slot], [veteran.ItemIds.Span[slot]], [1], total)))
                .Should().Be(OpStatus.Ok);
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn + 1).Gold.Should().Be(1_000_000L - total, "the purchase charges what was quoted");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task Blacksmith_AtVillageSmithy_SellsGearQuotesRepairsAndRepairs()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-smith-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = FrontTileOf(VillageBuildingRole.Smithy);

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            ItemSlot worn = new(StarterGameCatalog.IronSword, 1, 9_001UL, Durability: 50f);
            uint ingot = economy.Items.ResolveId("iron_ingot");
            world.TryEnterWorld(Conn, Character("Smith Client", fx, fy, gold: 5_000, worn, new ItemSlot(ingot, 5))).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);

            // The village blacksmith works at the smithy's forge: the nearest Master Blacksmith to its door.
            System.Numerics.Vector2 door = new((fx + 0.5f) * 32f, (fy + 0.5f) * 32f);
            ulong smith = sink.Spawns
                .Where(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.MasterBlacksmith)
                .OrderBy(s => System.Numerics.Vector2.DistanceSquared(new(s.Snapshot.PositionX, s.Snapshot.PositionY), door))
                .First().Snapshot.NetworkId;

            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, smith))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            stock.Kind.Should().Be(TraderKind.Blacksmith);
            stock.CanRepair.Should().BeTrue();
            economy.Traders!.TryGet("blacksmith", out TraderProfile profile).Should().BeTrue();
            stock.ItemIds.ToArray().Should().NotBeEmpty().And.OnlyContain(id => profile.Entries.Any(e => e.ItemId == id), "weapons, armor, tools and smithing stock only");

            // The village blacksmith repairs the worn sword (50/200, 8 steps) for 3 iron ingots and a 25 gold fee.
            long goldBefore = sink.WalletSyncs.Count > 0 ? sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold : 5_000L;
            (await Run(world, world.SubmitRepairItemAsync(Conn, 0, (ushort)worn.ItemId, 8, RepairVenue.Blacksmith))).Should().Be(OpStatus.Ok);
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(goldBefore - 25);
            System.Collections.Generic.List<(ushort SlotIndex, ItemSlot Slot)> inventory = [];
            world.TryGetInventorySnapshot(Conn, inventory).Should().BeTrue();
            inventory.First(x => x.SlotIndex == 0).Slot.Durability.Should().Be(200f, "the sword is whole again");
            inventory.First(x => x.SlotIndex == 1).Slot.Quantity.Should().Be(2, "3 of the 5 ingots were spent");

            // No sanctuary blacksmith is spawned at the world spawn.
            System.Numerics.Vector2 spawn = world.DefaultSpawnWorldPosition;
            world.TryEnterWorld(Conn + 1, Character("Spawn Client", (int)(spawn.X / 32f), (int)(spawn.Y / 32f), gold: 0)).Status.Should().Be(OpStatus.Ok);
            Step(world, 4);
            sink.Spawns
                .Where(s => s.Snapshot.Kind == EntityKind.Npc &&
                            s.Snapshot.ArchetypeId == WorldActorCatalog.MasterBlacksmith &&
                            System.Numerics.Vector2.Distance(new(s.Snapshot.PositionX, s.Snapshot.PositionY), spawn) < 10f * 32f)
                .Should().BeEmpty("world spawn no longer hosts a sanctuary NPC");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task SellBatch_ThroughTheTick_AppliesExactlyTheBasketOrNothing()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-basket-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = MerchantFrontTile();
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            uint leather = world.Features.Tables.Items!.ResolveId("leather");
            uint pelt = world.Features.Tables.Items!.ResolveId("beast_pelt");
            world.TryEnterWorld(Conn, Character("Seller", fx, fy, gold: 100, new ItemSlot(leather, 10), new ItemSlot(pelt, 20))).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            long total = (7L * SellPrice(stock, leather)) + (20L * SellPrice(stock, pelt));

            // One line asks for more pelts than the bag holds: nothing is sold, not even the good line.
            int wallets = sink.WalletSyncs.Count;
            WorldMutationOutcome bad = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, merchant, [0, 1], [(ushort)leather, (ushort)pelt], [7, 21], total + SellPrice(stock, pelt)));
            bad.Status.Should().Be(OpStatus.Conflict);
            TraderBatchReceipt.Unpack(bad.Revision).Should().Be(new TraderBatchReceipt(TradeBatchError.BagChanged, 1));
            sink.WalletSyncs.Count.Should().Be(wallets, "a refused basket pays nothing");
            Bag(world).Should().Equal([new ItemSlot(leather, 10), new ItemSlot(pelt, 20)], "a refused basket leaves the bag as it was");

            // A total the server does not agree with is refused, and a fresh stock is pushed for the re-confirm.
            int stocks = sink.TraderStocks.Count;
            WorldMutationOutcome stale = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, merchant, [0, 1], [(ushort)leather, (ushort)pelt], [7, 20], total - 1));
            TraderBatchReceipt.Unpack(stale.Revision).Error.Should().Be(TradeBatchError.PricesChanged);
            sink.TraderStocks.Count.Should().Be(stocks + 1, "the window gets the current prices to re-confirm against");
            Bag(world).Should().Equal([new ItemSlot(leather, 10), new ItemSlot(pelt, 20)]);

            // The confirmed basket: exactly its gold in, exactly its units out.
            WorldMutationOutcome ok = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, merchant, [0, 1], [(ushort)leather, (ushort)pelt], [7, 20], total));
            ok.Status.Should().Be(OpStatus.Ok);
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(100 + total);
            Bag(world).Should().Equal([new ItemSlot(leather, 3), ItemSlot.Empty]);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task BuyBatch_ThroughTheTick_AppliesExactlyTheCartOrNothing()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-cart-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = MerchantFrontTile();
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            world.TryEnterWorld(Conn, Character("Buyer", fx, fy, gold: 50_000)).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            stock.ItemIds.Length.Should().BeGreaterThan(1);
            long total = stock.UnitPrices.Span[0] + (long)stock.UnitPrices.Span[1];

            // Asking for more than is left on the second line buys nothing at all, and the stock as it is now is sent.
            int pushes = sink.TraderStocks.Count(t => t.ConnectionId == Conn);
            WorldMutationOutcome soldOut = await RunOutcome(world, world.Trade.SubmitTraderBuyBatchAsync(
                Conn, merchant, stock.Epoch, [0, 1], [stock.ItemIds.Span[0], stock.ItemIds.Span[1]], [1, (ushort)(stock.Remaining.Span[1] + 1)], total + ((long)stock.Remaining.Span[1] * stock.UnitPrices.Span[1])));
            TraderBatchReceipt.Unpack(soldOut.Revision).Should().Be(new TraderBatchReceipt(TradeBatchError.SoldOut, 1));
            Bag(world).Should().OnlyContain(slot => slot.IsEmpty, "a refused cart adds nothing");
            sink.TraderStocks.Count(t => t.ConnectionId == Conn).Should().Be(pushes + 1);

            // The confirmed cart: exactly its gold out and one unit of each line in.
            WorldMutationOutcome ok = await RunOutcome(world, world.Trade.SubmitTraderBuyBatchAsync(Conn, merchant, stock.Epoch, [0, 1], [stock.ItemIds.Span[0], stock.ItemIds.Span[1]], [1, 1], total));
            ok.Status.Should().Be(OpStatus.Ok);
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(50_000 - total);
            TraderStockSnapshot after = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            after.Remaining.Span[0].Should().Be((ushort)(stock.Remaining.Span[0] - 1));
            after.Remaining.Span[1].Should().Be((ushort)(stock.Remaining.Span[1] - 1));

            // The trader restocked while the cart was open: refused as changed prices, with the new stock pushed.
            time.Advance(TimeSpan.FromSeconds(after.SecondsUntilRestock));
            long gold = sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold;
            WorldMutationOutcome restocked = await RunOutcome(world, world.Trade.SubmitTraderBuyBatchAsync(Conn, merchant, stock.Epoch, [0], [stock.ItemIds.Span[0]], [1], stock.UnitPrices.Span[0]));
            TraderBatchReceipt.Unpack(restocked.Revision).Error.Should().Be(TradeBatchError.PricesChanged);
            sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock.Epoch.Should().Be(stock.Epoch + 1, "the re-confirm is against the new stock");
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(gold);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task OreBroker_AtOreExchange_BuysOreAt35PercentAndRefusesFood()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-ore-broker-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = FrontTileOf(VillageBuildingRole.OreExchange);

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            uint ironOre = world.Features.Tables.Items!.ResolveId("iron_ore");
            uint bread = world.Features.Tables.Items!.ResolveId("bread");
            uint berries = world.Features.Tables.Items!.ResolveId("berries");
            world.TryEnterWorld(Conn, CharacterWithBag("Miner", fx, fy, gold: 100, new ItemSlot(ironOre, 5), new ItemSlot(bread, 2), new ItemSlot(berries, 3))).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);

            System.Numerics.Vector2 door = new((fx + 0.5f) * 32f, (fy + 0.5f) * 32f);
            ulong broker = sink.Spawns
                .Where(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.OreBroker)
                .OrderBy(s => System.Numerics.Vector2.DistanceSquared(new(s.Snapshot.PositionX, s.Snapshot.PositionY), door))
                .First().Snapshot.NetworkId;

            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, broker))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            stock.Kind.Should().Be(TraderKind.OreBroker);
            stock.CanRepair.Should().BeFalse();
            SellPrice(stock, ironOre).Should().Be(5, "iron_ore basePrice 15 * 35% buyback ratio = 5");
            stock.SellItemIds.Span.Contains((ushort)bread).Should().BeFalse("out-of-specialty food is excluded from sell quotes");
            stock.SellItemIds.Span.Contains((ushort)berries).Should().BeFalse();

            WorldMutationOutcome refuseBread = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, broker, [1], [(ushort)bread], [2], 4));
            refuseBread.Status.Should().Be(OpStatus.Invalid);
            TraderBatchReceipt.Unpack(refuseBread.Revision).Should().Be(new TraderBatchReceipt(TradeBatchError.NotSellable, 0));

            WorldMutationOutcome refuseBerries = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, broker, [2], [(ushort)berries], [3], 0));
            refuseBerries.Status.Should().Be(OpStatus.Invalid);
            TraderBatchReceipt.Unpack(refuseBerries.Revision).Should().Be(new TraderBatchReceipt(TradeBatchError.NotSellable, 0));

            WorldMutationOutcome acceptOre = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, broker, [0], [(ushort)ironOre], [5], 25));
            acceptOre.Status.Should().Be(OpStatus.Ok);
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(125);
            Bag(world)[0].IsEmpty.Should().BeTrue();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task Provisioner_AtFoodMarket_BuysFoodAt35PercentAndRefusesOreAndStone()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-provisioner-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = FrontTileOf(VillageBuildingRole.FoodMarket);

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            uint bread = world.Features.Tables.Items!.ResolveId("bread");
            uint roastMeat = world.Features.Tables.Items!.ResolveId("roast_meat");
            uint ironOre = world.Features.Tables.Items!.ResolveId("iron_ore");
            uint stoneChunk = world.Features.Tables.Items!.ResolveId("stone_chunk");
            world.TryEnterWorld(Conn, CharacterWithBag("Chef", fx, fy, gold: 100, new ItemSlot(bread, 3), new ItemSlot(roastMeat, 2), new ItemSlot(ironOre, 4), new ItemSlot(stoneChunk, 5))).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);

            System.Numerics.Vector2 door = new((fx + 0.5f) * 32f, (fy + 0.5f) * 32f);
            ulong provisioner = sink.Spawns
                .Where(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.Provisioner)
                .OrderBy(s => System.Numerics.Vector2.DistanceSquared(new(s.Snapshot.PositionX, s.Snapshot.PositionY), door))
                .First().Snapshot.NetworkId;

            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, provisioner))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            stock.Kind.Should().Be(TraderKind.Provisioner);
            stock.CanRepair.Should().BeFalse();
            SellPrice(stock, bread).Should().Be(2, "bread basePrice 8 * 35% buyback ratio = 2");
            SellPrice(stock, roastMeat).Should().Be(4, "roast_meat basePrice 14 * 35% buyback ratio = 4");
            stock.SellItemIds.Span.Contains((ushort)ironOre).Should().BeFalse("out-of-specialty ore is excluded from sell quotes");
            stock.SellItemIds.Span.Contains((ushort)stoneChunk).Should().BeFalse("out-of-specialty stone is excluded from sell quotes");

            WorldMutationOutcome refuseOre = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, provisioner, [2], [(ushort)ironOre], [4], 8));
            refuseOre.Status.Should().Be(OpStatus.Invalid);
            TraderBatchReceipt.Unpack(refuseOre.Revision).Should().Be(new TraderBatchReceipt(TradeBatchError.NotSellable, 0));

            WorldMutationOutcome refuseStone = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, provisioner, [3], [(ushort)stoneChunk], [5], 5));
            refuseStone.Status.Should().Be(OpStatus.Invalid);
            TraderBatchReceipt.Unpack(refuseStone.Revision).Should().Be(new TraderBatchReceipt(TradeBatchError.NotSellable, 0));

            WorldMutationOutcome acceptFood = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, provisioner, [0, 1], [(ushort)bread, (ushort)roastMeat], [3, 2], 14));
            acceptFood.Status.Should().Be(OpStatus.Ok);
            sink.WalletSyncs.Last(w => w.ConnectionId == Conn).Gold.Should().Be(114);
            Bag(world).Should().Equal([ItemSlot.Empty, ItemSlot.Empty]);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task Blacksmith_SellingTheHeldWeapon_StatsAndLookFollowInTheSameTick()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-held-sale-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            (int fx, int fy) = FrontTileOf(VillageBuildingRole.Smithy);
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            uint sword = world.Features.Tables.Items!.ResolveId("wood_sword");
            default(ItemEnchantments).TryAppend(new EnchantLine(13, 1), out ItemEnchantments hale).Should().BeTrue();
            ItemSlot held = new(sword, 1, InstanceId: 909UL, Durability: 70f, Enchantments: hale);
            world.TryEnterWorld(Conn, Character("Seller", fx, fy, gold: 100, held)).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);
            float armed = sink.LatestStats[Conn].MaxHealth;
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.MasterBlacksmith).Snapshot.NetworkId;
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;

            (await Run(world, SellLine(world, merchant, stock, 0, (ushort)sword, 1))).Should().Be(OpStatus.Ok);

            sink.LatestStats[Conn].MaxHealth.Should().BeLessThan(armed, "the sword and its health are sold");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    private static int SellPrice(TraderStockSnapshot stock, uint itemId) => stock.SellPrices.Span[stock.SellItemIds.Span.IndexOf((ushort)itemId)];

    private static ItemSlot[] Bag(AuthoritativeWorld world)
    {
        System.Collections.Generic.List<(ushort SlotIndex, ItemSlot Slot)> inventory = [];
        world.TryGetInventorySnapshot(Conn, inventory).Should().BeTrue();
        ItemSlot[] first = new ItemSlot[2];
        foreach ((ushort index, ItemSlot slot) in inventory)
        {
            if (index < first.Length)
            {
                first[index] = slot;
            }
        }

        return first;
    }

    // A one-line cart or basket through the live batch path; the single-line opcodes were retired by ADR-038.
    private static ValueTask<WorldMutationOutcome> BuyLine(AuthoritativeWorld world, ulong merchant, TraderStockSnapshot stock, int slot, ushort quantity, long epoch)
    {
        bool known = (uint)slot < (uint)stock.ItemIds.Length;
        return world.Trade.SubmitTraderBuyBatchAsync(
            Conn,
            merchant,
            epoch,
            [(byte)slot],
            [known ? stock.ItemIds.Span[slot] : (ushort)0],
            [quantity],
            known ? (long)quantity * stock.UnitPrices.Span[slot] : 0L);
    }

    private static ValueTask<WorldMutationOutcome> SellLine(AuthoritativeWorld world, ulong merchant, TraderStockSnapshot stock, ushort bagSlot, ushort itemId, ushort quantity) =>
        world.Trade.SubmitTraderSellBatchAsync(Conn, merchant, [bagSlot], [itemId], [quantity], (long)quantity * SellPrice(stock, itemId));

    private static async Task<WorldMutationOutcome> RunOutcome(AuthoritativeWorld world, ValueTask<WorldMutationOutcome> pending)
    {
        world.StepFixedTick();
        return await pending.ConfigureAwait(true);
    }

    private static async Task<OpStatus> Run(AuthoritativeWorld world, ValueTask<WorldMutationOutcome> pending)
    {
        world.StepFixedTick();
        return (await pending.ConfigureAwait(true)).Status;
    }

    private static void Step(AuthoritativeWorld world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.StepFixedTick();
        }
    }

    /// <summary>
    /// Stores a fixed gameplay secret as this world's persisted secret (ADR-026), so the rolled stock is known to the
    /// assertions; every boot below still loads it through the store like the host does.
    /// </summary>
    private static Task SeedGameplaySecretAsync(SqliteConnectionFactory factory) =>
        SeedGameplaySecretAsync(new SqlGameplaySecretStore(new SqliteDatabase(factory)));

    private static async Task SeedGameplaySecretAsync(IGameplaySecretStore secrets)
    {
        byte[] secret = new byte[GameplayKey.SizeInBytes];
        TestGameplayEntropy.Key(TraderWorldSecret).WriteBytes(secret);
        _ = await secrets.GetOrCreateAsync(secret).ConfigureAwait(true);
    }

    [Fact]
    public async Task FlushDirtyPersistence_TraderSaveFailsOnce_SaleIsRetriedAndSurvivesRestart()
    {
        // A lost retry would refill sold-out stock after a restart: items minted through the economy.
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-trader-retry-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            FailFirstSaveTraderStockStore repository = new();
            (int fx, int fy) = MerchantFrontTile();

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time, repository).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            world.TryEnterWorld(Conn, Character("Buyer", fx, fy, gold: 5_000)).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            int slot = Enumerable.Range(0, stock.Remaining.Length)
                .First(i => stock.Remaining.Span[i] >= 2 && stock.UnitPrices.Span[i] >= 4);
            (await Run(world, BuyLine(world, merchant, stock, slot, 2, stock.Epoch))).Should().Be(OpStatus.Ok);

            Func<Task> failingFlush = () => world.FlushDirtyPersistenceAsync();
            await failingFlush.Should().ThrowAsync<IOException>("the store is down for the first save");
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

            RecordingOutboundSink sink2 = new();
            AuthoritativeWorld restarted = await CreateWorldAsync(factory, sink2, time, repository).ConfigureAwait(true);
            await restarted.InitializeFromStoreAsync().ConfigureAwait(true);
            restarted.TryEnterWorld(Conn, Character("Buyer2", fx, fy, gold: 10)).Status.Should().Be(OpStatus.Ok);
            Step(restarted, 12);
            ulong merchant2 = sink2.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
            (await Run(restarted, restarted.Trade.SubmitTraderOpenAsync(Conn, merchant2))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot reloaded = sink2.TraderStocks.Last().Stock;
            reloaded.Epoch.Should().Be(stock.Epoch, "same clock, same restock window");
            reloaded.Remaining.Span[slot].Should().Be((ushort)(stock.Remaining.Span[slot] - 2), "the sale from the failed flush was retried, so it survives the restart");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    public enum FailingStore
    {
        Trader,
        Characters,
        Chunks,
    }

    [Theory]
    [InlineData(FailingStore.Trader)]
    [InlineData(FailingStore.Characters)]
    [InlineData(FailingStore.Chunks)]
    public async Task FlushDirtyPersistence_OneStoreFails_OthersStillSaveThisCycleAndTheFailedOneRetriesNext(FailingStore failing)
    {
        // A broken store must never stop the others: a trader-table outage that skipped character saves would roll
        // every player back on the next crash. Chunks and characters are one commit (ADR-103 D9), so neither of the two
        // is saved without the other.
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-flush-isolation-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L));
            FailFirstSaveTraderStockStore traders = new(failing == FailingStore.Trader);
            FailFirstSaveStore characters = new(failing == FailingStore.Characters);
            FailFirstSaveStore chunks = new(failing == FailingStore.Chunks);
            (int fx, int fy) = MerchantFrontTile();

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time, traders, characters, chunks).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            CharacterRecord buyer = Character("Builder", fx, fy, gold: 5_000, firstBagItem: new ItemSlot(StarterGameCatalog.WoodLog, 30));
            world.TryEnterWorld(Conn, buyer).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);

            // Dirty all three stores: a trader sale, a placed wall (chunk delta) and the buyer's wallet (character).
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            int slot = Array.FindIndex(stock.Remaining.ToArray(), r => r >= 1);
            (await Run(world, BuyLine(world, merchant, stock, slot, 1, stock.Epoch))).Should().Be(OpStatus.Ok);
            PlaceWallNear(world, fx, fy).Should().BeTrue("a wall placed near the buyer dirties a chunk");

            Func<Task> flush = () => world.FlushDirtyPersistenceAsync();
            await flush.Should().ThrowAsync<IOException>("the failure is still surfaced for the host to log");

            (traders.Saves > 0).Should().Be(failing != FailingStore.Trader, "trader sales save unless their own store failed");
            characters.SavedIds.Contains(buyer.Id).Should().Be(failing == FailingStore.Trader, "characters save with the chunks");

            // The store in memory writes the chunks first and is no transaction: only a database takes them back.
            (chunks.Saves > 0).Should().Be(failing != FailingStore.Chunks, "chunk deltas save unless their own store failed");

            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

            traders.Saves.Should().BePositive("trader sales are retried");
            characters.SavedIds.Should().Contain(buyer.Id, "characters are retried");
            chunks.Saves.Should().BePositive("chunk deltas are retried");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task Transfer_WithUnsavedFarmPlots_SavesTraderSalesBeforeTheBag()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-farm-transfer-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            FailFirstSaveTraderStockStore traders = new(failFirstSave: false);
            MemoryFarmPlotStore plots = new();
            (int fx, int fy) = MerchantFrontTile();
            RecordingOutboundSink sink = new();
            Carbon.Maps.Farming.FarmingRules farming = Carbon.Maps.Farming.FarmingRules.LoadFromJson(await File.ReadAllTextAsync(Path.Combine(configDir, "farming.json")).ConfigureAwait(true));
            Carbon.Maps.Farming.FarmingOddsDocument odds = Carbon.Maps.Farming.FarmingRules.LoadOdds(await File.ReadAllTextAsync(Path.Combine(configDir, "farming_odds.json")).ConfigureAwait(true));
            GameplayEntropy entropy = await GameplayEntropy.LoadAsync(new SqlGameplaySecretStore(new SqliteDatabase(factory)), null, null, 30).ConfigureAwait(true);
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with
            {
                WorldSeed = Seed,
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = new SqlCharacterStore(new SqliteDatabase(factory)),
                Economy = GameEconomy.LoadFromDirectory(configDir),
                TraderStock = traders,
                FarmPlots = plots,
                WorldRows = plots,
                Farming = farming,
                FarmingOdds = odds,
                Entropy = entropy,
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            CharacterRecord buyer = Character("Farmer", fx, fy, gold: 5_000, firstBagItem: new ItemSlot(StarterGameCatalog.WoodLog, 30));
            world.TryEnterWorld(Conn, buyer).Status.Should().Be(OpStatus.Ok);
            Step(world, 12);
            ulong merchant = sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == WorldActorCatalog.VillageMerchant).Snapshot.NetworkId;
            (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, merchant))).Should().Be(OpStatus.Ok);
            TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
            int slot = Array.FindIndex(stock.Remaining.ToArray(), r => r >= 1);
            (await Run(world, BuyLine(world, merchant, stock, slot, 1, stock.Epoch))).Should().Be(OpStatus.Ok);
            PlacePlotNear(world, fx, fy).Should().BeTrue("a plot near the buyer is not saved yet");

            await world.FlushTransferredPlayerAsync(buyer).ConfigureAwait(true);

            plots.Commits.Should().ContainSingle().Which.Characters.Should().Contain(c => c.Id == buyer.Id);
            traders.Saves.Should().Be(1, "the bag bought from the trader, so the sale is saved with it");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    private static bool PlacePlotNear(AuthoritativeWorld world, int tileX, int tileY)
    {
        foreach ((int dx, int dy) in new[] { (0, 2), (0, -2), (-2, 0), (2, 0), (2, 2), (-2, -2), (2, -2), (-2, 2), (1, 2), (-1, -2), (3, 0), (-3, 0) })
        {
            world.Chunks.LayTile(tileX + dx, tileY + dy, new Carbon.Maps.Data.MapTile(Carbon.Maps.Biomes.BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            if (world.TryPlaceStructure(Conn, tileX + dx, tileY + dy, Carbon.Contracts.Maps.Building.StructureKind.FarmPlot).Status == OpStatus.Ok)
            {
                return true;
            }
        }

        return false;
    }

    private static bool PlaceWallNear(AuthoritativeWorld world, int tileX, int tileY)
    {
        foreach ((int dx, int dy) in new[] { (0, 2), (0, -2), (-2, 0), (2, 0), (2, 2), (-2, -2), (2, -2), (-2, 2), (1, 2), (-1, -2), (3, 0), (-3, 0) })
        {
            if (world.TryPlaceStructure(Conn, tileX + dx, tileY + dy, Carbon.Contracts.Maps.Building.StructureKind.WoodWall).Status == OpStatus.Ok)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A character and chunk-delta store whose first save fails when asked to, then records what it saved.</summary>
    private sealed class FailFirstSaveStore(bool failFirstSave) : ICharacterStore, IChunkDeltaStore
    {
        private bool _failed = !failFirstSave;

        public int Saves { get; private set; }

        public System.Collections.Generic.HashSet<Guid> SavedIds { get; } = [];

        public Task SaveBatchAsync(System.Collections.Generic.IReadOnlyList<CharacterRecord> characters, System.Threading.CancellationToken ct = default)
        {
            this.FailOnce();
            this.Saves++;
            foreach (CharacterRecord character in characters)
            {
                _ = this.SavedIds.Add(character.Id);
            }

            return Task.CompletedTask;
        }

        public Task SaveBatchAsync(System.Collections.Generic.IReadOnlyList<ChunkDeltaRecord> deltas, System.Threading.CancellationToken ct = default)
        {
            this.FailOnce();
            this.Saves++;
            return Task.CompletedTask;
        }

        public Task<System.Collections.Generic.IReadOnlyList<ChunkDeltaRecord>> LoadAllAsync(System.Threading.CancellationToken ct = default) =>
            Task.FromResult<System.Collections.Generic.IReadOnlyList<ChunkDeltaRecord>>([]);

        public Task<System.Collections.Generic.IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, System.Threading.CancellationToken ct = default) =>
            Task.FromResult<System.Collections.Generic.IReadOnlyList<CharacterRecord>>([]);

        public Task<CharacterRecord?> FindByIdAsync(Guid characterId, System.Threading.CancellationToken ct = default) => Task.FromResult<CharacterRecord?>(null);

        public Task<bool> ExistsByNameAsync(string name, System.Threading.CancellationToken ct = default) => Task.FromResult(false);

        public Task<bool> TryCreateAsync(CharacterRecord character, System.Threading.CancellationToken ct = default) => Task.FromResult(true);

        private void FailOnce()
        {
            if (!_failed)
            {
                _failed = true;
                throw new IOException("store unreachable");
            }
        }
    }

    /// <summary>An in-memory trader store whose first save fails, like a database that is briefly unreachable.</summary>
    private sealed class FailFirstSaveTraderStockStore(bool failFirstSave = true) : ITraderStockStore
    {
        private readonly InMemoryTraderStockStore _inner = new();
        private bool _failed = !failFirstSave;

        public int Saves { get; private set; }

        public Task<System.Collections.Generic.IReadOnlyList<TraderStockRecord>> LoadAllAsync(System.Threading.CancellationToken ct = default) =>
            _inner.LoadAllAsync(ct);

        public Task SaveBatchAsync(System.Collections.Generic.IReadOnlyList<TraderStockRecord> sales, System.Threading.CancellationToken ct = default)
        {
            if (!_failed)
            {
                _failed = true;
                throw new IOException("trader store unreachable");
            }

            this.Saves++;
            return _inner.SaveBatchAsync(sales, ct);
        }
    }

    /// <summary>Boots a world like the host does: the gameplay secret comes from the database, the boot salt is fresh.</summary>
    private static Task<AuthoritativeWorld> CreateWorldAsync(
        SqliteConnectionFactory factory,
        RecordingOutboundSink sink,
        TimeProvider time,
        ITraderStockStore? traderStock = null,
        ICharacterStore? characters = null,
        IChunkDeltaStore? chunks = null) =>
        CreateWorldAsync(
            new SqlGameplaySecretStore(new SqliteDatabase(factory)),
            chunks ?? new SqlChunkDeltaStore(new SqliteDatabase(factory)),
            characters ?? new SqlCharacterStore(new SqliteDatabase(factory)),
            traderStock ?? new SqlTraderStockStore(new SqliteDatabase(factory)),
            sink,
            time);

    private static async Task<AuthoritativeWorld> CreateWorldAsync(
        IGameplaySecretStore secrets,
        IChunkDeltaStore chunks,
        ICharacterStore characters,
        ITraderStockStore traderStock,
        RecordingOutboundSink sink,
        TimeProvider time)
    {
        GameplayEntropy entropy = await GameplayEntropy.LoadAsync(secrets, null, null, 30).ConfigureAwait(true);
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameEconomy economy = GameEconomy.LoadFromDirectory(configDir);
        economy.Traders.Should().NotBeNull("traders.json ships with the server config");
        return TestWorld.Create(sink, d => d with
        {
            WorldSeed = Seed,
            ChunkDeltaStore = chunks,
            CharacterStore = characters,
            WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunks),
            Time = time,
            Economy = economy,
            TraderStock = traderStock,
            Entropy = entropy,
        });
    }

    private static CharacterRecord Character(string name, int tileX, int tileY, long gold, ItemSlot firstBagItem = default, ItemSlot secondBagItem = default) =>
        CharacterWithBag(name, tileX, tileY, gold, firstBagItem, secondBagItem);

    private static CharacterRecord CharacterWithBag(string name, int tileX, int tileY, long gold, params ItemSlot[] bagItems)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < bagItems.Length; i++)
        {
            if (!bagItems[i].IsEmpty)
            {
                bag.SetSlot(i, in bagItems[i]);
            }
        }

        return new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            10,
            default,
            (tileX + 0.5f) * 32f,
            (tileY + 0.5f) * 32f,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBlob: InventoryBinaryCodec.Serialize(bag),
            UpdatedAtUtc: ManualClock.DefaultStart,
            Gold: gold);
    }

    // The tile in front of the nearest river village's market stall (free ground, beside the merchant).
    private static (int X, int Y) MerchantFrontTile() => FrontTileOf(VillageBuildingRole.Stall);

    // The tile in front of the entrance of the nearest river village's building with this role.
    private static (int X, int Y) FrontTileOf(VillageBuildingRole role)
    {
        ProceduralWorldGenerator gen = new(Seed);
        for (int ring = 0; ring < 6; ring++)
        {
            for (int sy = -ring; sy <= ring; sy++)
            {
                for (int sx = -ring; sx <= ring; sx++)
                {
                    if (gen.Landmarks.GetSite(sx, sy).Type != PointOfInterestKind.RiverVillage)
                    {
                        continue;
                    }

                    foreach (VillagePlot plot in gen.Landmarks.GetLayout(sx, sy).Plots)
                    {
                        if (plot.Role == role)
                        {
                            return role == VillageBuildingRole.Smithy && VillageBlueprint.TryGetNpcTile(plot, out int nx, out int ny)
                                ? (nx, ny)
                                : VillageBlueprint.FrontTile(plot);
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException($"No river village with a {role} near the origin.");
    }
}
