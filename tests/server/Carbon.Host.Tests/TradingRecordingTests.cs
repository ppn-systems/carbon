// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Economy;
using Carbon.Economy.Trading;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Worlds;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Who stands where in a settlement, what each trader shows and what each refusal answers, recorded before the trade and
/// the villagers were split into parts. A difference is a change of behaviour, the order of network ids included.
/// </summary>
public sealed class TradingRecordingTests
{
    private const ulong Secret = 2026UL;
    private const ulong StockSeed = 1337UL;

    // Christmas, so the festival keeper stands in Skyhaven too.
    private const long Start = 1_798_000_000L;

    // Store, smithy, stall, ore exchange and food market.
    private static readonly int[] s_traderRoles = [1, 2, 3, 6, 7];

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Theory]
    [InlineData(1337UL)]
    [InlineData(7UL)]
    [InlineData(2026UL)]
    public void Villagers_OfOneSettlementOfEachKind_AreThoseRecorded(ulong seed)
    {
        StringBuilder text = new();
        ProceduralWorldGenerator generator = new(seed);
        foreach (PointOfInterestKind kind in new[]
        {
            PointOfInterestKind.RiverVillage, PointOfInterestKind.DesertVillage, PointOfInterestKind.SnowVillage,
            PointOfInterestKind.SwampVillage, PointOfInterestKind.MountainShrine,
        })
        {
            PointOfInterest site = FirstSite(generator, kind);
            Recorder r = new(seed);
            _ = r.Enter(1UL, site.TileX, site.TileY);
            _ = text.Append(CultureInfo.InvariantCulture, $"# {kind} at {site.TileX},{site.TileY}\n");
            r.AppendVillagers(text);
        }

        Verify($"villagers-{seed}", text);
    }

    [Fact]
    public void Villagers_OfSkyhaven_AreThoseRecorded()
    {
        WorldTemplateCatalog.LoadEmbedded().TryGet("skyhaven", out WorldTemplate? template).Should().BeTrue();
        RecordingOutboundSink sink = new();
        ulong tick = 0UL;
        AuthoritativeWorld world = TestWorld.Create(sink, _ => TestWorld.Dependencies(template!, sink) with
        {
            Economy = s_economy,
            Time = new TickClock(DateTimeOffset.FromUnixTimeSeconds(Start), 1, () => tick, ulong.MaxValue),
            Entropy = TestGameplayEntropy.Create(Secret),
        });
        world.TryEnterWorld(1UL, Character(world.DefaultSpawnWorldPosition, 0L, [], "skyhaven")).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 31; i++)
        {
            world.StepFixedTick();
        }

        StringBuilder text = new();
        Append(text, world);
        Verify("villagers-skyhaven", text);
    }

    [Fact]
    public async Task Stock_OfEachTrader_WithAFilledBag_IsThatRecorded()
    {
        StringBuilder text = new();
        PointOfInterest village = VillageWithEveryTrader(new ProceduralWorldGenerator(StockSeed));
        Recorder r = new(StockSeed);
        _ = r.Enter(1UL, village.TileX, village.TileY);
        List<(ulong Id, NpcActorProfile Profile)> traders =
        [
            .. WorldProbe.Actors(r.World).Where(a => a.Value.TraderProfileId is not null &&
                    Vector2.Distance(a.Value.HomePos, Tile(village.TileX, village.TileY)) <= village.Radius * 32f)
                .OrderBy(a => a.Key).Select(a => (a.Key, a.Value)),
        ];
        traders.Should().HaveCount(6);

        ulong connection = 10UL;
        foreach ((ulong id, NpcActorProfile trader) in traders)
        {
            _ = r.Enter(connection, trader.HomePos, 1_000L, FilledBag());
            await r.OpenAsync(connection, id).ConfigureAwait(true);
            r.AppendStock(text, trader.TraderProfileId!, connection);
            connection++;
        }

        // The wandering trader: a first world finds where it stands during a visit.
        long arrives = NextVisit(village, Start);
        Recorder scout = new(StockSeed, arrives + 60);
        _ = scout.Enter(1UL, village.TileX, village.TileY);
        scout.Step(400);
        (ulong wanderer, NpcActorProfile stands) = scout.Wanderer();
        _ = scout.Enter(10UL, stands.HomePos, 1_000L, FilledBag());
        await scout.OpenAsync(10UL, wanderer).ConfigureAwait(true);
        _ = text.Append(CultureInfo.InvariantCulture, $"wanderer stands {wanderer} {Describe(stands)}\n");
        scout.AppendStock(text, "wanderer", 10UL);

        Verify("stock", text);
    }

    [Fact]
    public async Task Refusals_OfATrade_AreThoseRecorded()
    {
        StringBuilder text = new();
        PointOfInterest village = VillageWithEveryTrader(new ProceduralWorldGenerator(StockSeed));
        Recorder r = new(StockSeed);
        _ = r.Enter(1UL, village.TileX, village.TileY);
        (ulong merchant, NpcActorProfile profile) = r.Trader("merchant");
        ulong guard = WorldProbe.Actors(r.World).First(a => a.Value.ArchetypeId == 201).Key;
        _ = r.Enter(10UL, profile.HomePos, 100_000L, FilledBag());
        _ = r.Enter(11UL, profile.HomePos + new Vector2(40f * 32f, 0f), 100_000L, FilledBag());
        PlayerState dead = r.Enter(12UL, profile.HomePos, 100_000L, FilledBag());
        PlayerState partner = r.Enter(13UL, profile.HomePos, 100_000L, FilledBag());

        await r.OpenAsync(10UL, merchant).ConfigureAwait(true);
        TraderStockSnapshot stock = r.Sink.TraderStocks.Last(s => s.ConnectionId == 10UL).Stock;
        ushort item = stock.ItemIds.Span[0];
        ushort left = stock.Remaining.Span[0];
        long price = stock.UnitPrices.Span[0];
        int sellable = BagSlotOf(r.State(10UL), stock.SellItemIds.Span[0]);
        ushort sellId = stock.SellItemIds.Span[0];
        long sellPrice = stock.SellPrices.Span[0];
        long epoch = stock.Epoch;
        TraderRequests t = new(r.World, merchant);

        await r.RecordAsync(text, "open: unknown trader", r.World.Trade.SubmitTraderOpenAsync(10UL, 0xDEADUL)).ConfigureAwait(true);
        await r.RecordAsync(text, "open: an actor that trades nothing", r.World.Trade.SubmitTraderOpenAsync(10UL, guard)).ConfigureAwait(true);
        await r.RecordAsync(text, "open: nobody", r.World.Trade.SubmitTraderOpenAsync(99UL, merchant)).ConfigureAwait(true);
        await r.RecordAsync(text, "open: too far", t.Open(11UL)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: too far", t.Buy(11UL, epoch, 0, item, 1, price)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: too far", t.Sell(11UL, sellable, sellId, 1, sellPrice)).ConfigureAwait(true);
        WorldProbe.Kill(r.World, dead);
        await r.RecordAsync(text, "open: dead", t.Open(12UL)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: dead", t.Buy(12UL, epoch, 0, item, 1, price)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: dead", t.Sell(12UL, sellable, sellId, 1, sellPrice)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: unknown trader", r.World.Trade.SubmitTraderBuyBatchAsync(10UL, 0xDEADUL, epoch, [0], [item], [1], price)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: empty", r.World.Trade.SubmitTraderBuyBatchAsync(10UL, merchant, epoch, [], [], [], 0)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: uneven", r.World.Trade.SubmitTraderBuyBatchAsync(10UL, merchant, epoch, [0], [item, item], [1], price)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: too many lines", r.World.Trade.SubmitTraderBuyBatchAsync(10UL, merchant, epoch, new byte[17], new ushort[17], new ushort[17], 0)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: empty", r.World.Trade.SubmitTraderSellBatchAsync(10UL, merchant, [], [], [], 0)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: uneven", r.World.Trade.SubmitTraderSellBatchAsync(10UL, merchant, [0], [sellId], [], 0)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: too many lines", r.World.Trade.SubmitTraderSellBatchAsync(10UL, merchant, new ushort[200], new ushort[200], new ushort[200], 0)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: wrong total", t.Buy(10UL, epoch, 0, item, 1, price + 1)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: old epoch", t.Buy(10UL, epoch - 1, 0, item, 1, price)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: another item", t.Buy(10UL, epoch, 0, (ushort)(item + 1), 1, price)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: no such slot", t.Buy(10UL, epoch, 99, item, 1, price)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: sold out", t.Buy(10UL, epoch, 0, item, (ushort)(left + 1), price * (left + 1))).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: wrong total", t.Sell(10UL, sellable, sellId, 1, sellPrice + 1)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: empty slot", t.Sell(10UL, PlayerInventoryLayout.BagLimit - 1, sellId, 1, sellPrice)).ConfigureAwait(true);

        await r.RunAsync(r.World.PlayerTrade.SubmitTradeRequestAsync(10UL, partner.Session.PlayerNetworkId)).ConfigureAwait(true);
        await r.RunAsync(r.World.PlayerTrade.SubmitTradeRespondAsync(13UL, r.State(10UL).Session.PlayerNetworkId, true)).ConfigureAwait(true);
        await r.RecordAsync(text, "open: frozen bag", t.Open(10UL)).ConfigureAwait(true);
        await r.RecordAsync(text, "buy: frozen bag", t.Buy(10UL, epoch, 0, item, 1, price)).ConfigureAwait(true);
        await r.RecordAsync(text, "sell: frozen bag", t.Sell(10UL, sellable, sellId, 1, sellPrice)).ConfigureAwait(true);

        // The wandering trader is gone from the second its visit ends.
        long arrives = NextVisit(village, Start);
        Recorder late = new(StockSeed, arrives + 60);
        _ = late.Enter(1UL, village.TileX, village.TileY);
        late.Step(400);
        (ulong wanderer, NpcActorProfile stands) = late.Wanderer();
        _ = late.Enter(10UL, stands.HomePos, 100_000L, FilledBag());
        await late.OpenAsync(10UL, wanderer).ConfigureAwait(true);
        TraderStockSnapshot visit = late.Sink.TraderStocks.Last(s => s.ConnectionId == 10UL).Stock;
        late.Jump(stands.DepartsAtUnixSeconds);
        await late.RecordAsync(text, "open: departed", late.World.Trade.SubmitTraderOpenAsync(10UL, wanderer)).ConfigureAwait(true);
        await late.RecordAsync(text, "buy: departed", late.World.Trade.SubmitTraderBuyBatchAsync(
            10UL, wanderer, visit.Epoch, [0], [visit.ItemIds.Span[0]], [1], visit.UnitPrices.Span[0])).ConfigureAwait(true);

        Verify("refusals", text);
    }

    private static int BagSlotOf(PlayerState state, ushort itemId)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (state.Inventory.Slots[i].ItemId == itemId)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No {itemId} in the bag.");
    }

    // Spread over the whole catalog, so every specialty finds something it buys, and one item twice.
    private static ItemSlot[] FilledBag()
    {
        ItemCatalogEntry[] priced = [.. s_economy.Items.All.ToArray().Where(i => i.BasePrice > 0).OrderBy(i => i.Id)];
        int room = PlayerInventoryLayout.BagLimit - 1;
        ItemSlot[] bag = new ItemSlot[room];
        for (int i = 0; i < room - 1; i++)
        {
            ItemCatalogEntry item = priced[i * priced.Length / (room - 1)];
            bag[i] = new ItemSlot(item.Id, 1, (ulong)(1_000 + i), Durability: item.MaxDurability);
        }

        // Something the ore broker and the scroll merchant take.
        string[] specialties = ["iron_ore", "copper_ore", "scroll_whirlwind"];
        for (int i = 0; i < specialties.Length; i++)
        {
            bag[i + 1] = new ItemSlot(s_economy.Items.ResolveId(specialties[i]), 1);
        }

        bag[room - 1] = bag[0];
        return bag;
    }

    private static PointOfInterest FirstSite(ProceduralWorldGenerator generator, PointOfInterestKind kind) =>
        Sites(generator).First(poi => poi.Type == kind);

    private static IEnumerable<PointOfInterest> Sites(ProceduralWorldGenerator generator)
    {
        for (int ring = 0; ring < 60; ring++)
        {
            for (int sy = -ring; sy <= ring; sy++)
            {
                for (int sx = -ring; sx <= ring; sx++)
                {
                    if (Math.Max(Math.Abs(sx), Math.Abs(sy)) == ring)
                    {
                        yield return generator.Landmarks.GetSite(sx, sy);
                    }
                }
            }
        }
    }

    private static PointOfInterest VillageWithEveryTrader(ProceduralWorldGenerator generator) =>
        Sites(generator).Where(poi => poi.Type == PointOfInterestKind.RiverVillage).First(poi =>
        {
            int sx = (int)Math.Floor(poi.TileX / (double)PointOfInterestResolver.SiteSize);
            int sy = (int)Math.Floor(poi.TileY / (double)PointOfInterestResolver.SiteSize);
            HashSet<int> roles = [];
            foreach (Carbon.Maps.Settlements.VillagePlot plot in generator.Landmarks.GetLayout(sx, sy).Plots)
            {
                _ = roles.Add((int)plot.Role);
            }

            return s_traderRoles.All(roles.Contains);
        });

    private static long NextVisit(in PointOfInterest village, long after)
    {
        GameplayKey key = TestGameplayEntropy.Key(Secret).Derive(GameplayDomain.WanderingTrader, 0UL);
        int window = 2 * 60 * 60;
        long index = after / window;
        long arrives;
        while (!WanderingSchedule.TryGetVisit(key, WanderingTraderService.KeyOf(in village), index, window, out arrives))
        {
            index++;
        }

        return arrives;
    }

    private static Vector2 Tile(int x, int y) => new((x + 0.5f) * 32f, (y + 0.5f) * 32f);

    private static CharacterRecord Character(Vector2 at, long gold, ItemSlot[] items, string worldId)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < items.Length; i++)
        {
            bag.SetSlot(i, in items[i]);
        }

        Guid id = Guid.NewGuid();
        return new(id, Guid.NewGuid(), $"G{id.ToString("N")[..10]}", 10UL, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, Gold: gold, WorldId: worldId);
    }

    private static string Describe(in NpcActorProfile a) => string.Create(
        CultureInfo.InvariantCulture,
        $"{a.Kind} {a.ArchetypeId} \"{a.Name}\" level={a.Level} at={a.HomePos.X},{a.HomePos.Y} health={a.MaxHealth} speed={a.MoveSpeed} radius={a.Radius} patrol={a.PatrolRadius} damage={a.AttackDamage} reward={a.ExperienceReward} profile={a.TraderProfileId ?? "-"} key={a.TraderKey} style={a.TraderStyle} departs={a.DepartsAtUnixSeconds}");

    private static void Append(StringBuilder text, AuthoritativeWorld world)
    {
        foreach (KeyValuePair<ulong, NpcActorProfile> actor in WorldProbe.Actors(world)
            .Where(a => a.Value.Kind == EntityKind.Npc).OrderBy(a => a.Key))
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"{actor.Key} {Describe(actor.Value)}\n");
        }
    }

    // The recording is read from the test's output. To record anew, copy the file this writes over the one in Recordings/.
    private static void Verify(string name, StringBuilder actual)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", name + ".txt");
        string expected = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : string.Empty;
        string now = actual.ToString();
        if (now != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), $"carbon-recording-{name}.txt");
            File.WriteAllText(written, now);
            now.Should().Be(expected, $"the behaviour recorded in Recordings/{name}.txt stays; what happens now is in {written}");
        }
    }

    private readonly record struct TraderRequests(AuthoritativeWorld World, ulong Trader)
    {
        public ValueTask<WorldMutationOutcome> Open(ulong connection) => this.World.Trade.SubmitTraderOpenAsync(connection, this.Trader);

        public ValueTask<WorldMutationOutcome> Buy(ulong connection, long epoch, byte slot, ushort item, ushort quantity, long total) =>
            this.World.Trade.SubmitTraderBuyBatchAsync(connection, this.Trader, epoch, [slot], [item], [quantity], total);

        public ValueTask<WorldMutationOutcome> Sell(ulong connection, int slot, ushort item, ushort quantity, long total) =>
            this.World.Trade.SubmitTraderSellBatchAsync(connection, this.Trader, [(ushort)slot], [item], [quantity], total);
    }

    private sealed class Recorder
    {
        private readonly long _start;
        private ulong _seconds;

        public Recorder(ulong worldSeed, long start = Start)
        {
            _start = start;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                WorldSeed = worldSeed,
                Economy = s_economy,
                TraderStock = new InMemoryTraderStockStore(),
                Time = new TickClock(DateTimeOffset.FromUnixTimeSeconds(start), 1, () => _seconds, ulong.MaxValue),
                Entropy = TestGameplayEntropy.Create(Secret),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public void Jump(long unixSeconds) => _seconds = (ulong)(unixSeconds - _start);

        public PlayerState Enter(ulong connection, int tileX, int tileY) => this.Enter(connection, Tile(tileX, tileY), 0L, []);

        public PlayerState Enter(ulong connection, Vector2 at, long gold, ItemSlot[] items)
        {
            this.World.TryEnterWorld(connection, Character(at, gold, items, "overworld")).Status.Should().Be(OpStatus.Ok);
            return this.State(connection);
        }

        public PlayerState State(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public async Task<WorldMutationOutcome> RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            return await pending.ConfigureAwait(true);
        }

        public async Task OpenAsync(ulong connection, ulong trader) =>
            (await this.RunAsync(this.World.Trade.SubmitTraderOpenAsync(connection, trader)).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        public (ulong Id, NpcActorProfile Profile) Trader(string profileId) =>
            WorldProbe.Actors(this.World).Where(a => a.Value.TraderProfileId == profileId).OrderBy(a => a.Key).Select(a => (a.Key, a.Value)).First();

        public (ulong Id, NpcActorProfile Profile) Wanderer() => this.Trader("wanderer");

        public void AppendVillagers(StringBuilder text) => Append(text, this.World);

        public async Task RecordAsync(StringBuilder text, string what, ValueTask<WorldMutationOutcome> pending)
        {
            int stocks = this.Sink.TraderStocks.Count;
            int slots = this.Sink.SlotChanges.Count;
            int wallets = this.Sink.WalletSyncs.Count;
            WorldMutationOutcome outcome = await this.RunAsync(pending).ConfigureAwait(true);
            TraderBatchReceipt receipt = TraderBatchReceipt.Unpack(outcome.Revision);
            _ = text.Append(CultureInfo.InvariantCulture,
                $"{what}: {outcome.Status} revision={outcome.Revision} {receipt.Error} line={receipt.Line} stocks={this.Sink.TraderStocks.Count - stocks} slots={this.Sink.SlotChanges.Count - slots} wallets={this.Sink.WalletSyncs.Count - wallets}\n");
        }

        public void AppendStock(StringBuilder text, string profileId, ulong connection)
        {
            TraderStockSnapshot s = this.Sink.TraderStocks.Last(t => t.ConnectionId == connection).Stock;
            _ = text.Append(CultureInfo.InvariantCulture,
                $"## {profileId}: kind={s.Kind} epoch={s.Epoch} restock={s.SecondsUntilRestock} repair={s.CanRepair} currency={s.Currency}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"items {string.Join(',', s.ItemIds.ToArray())}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"prices {string.Join(',', s.UnitPrices.ToArray())}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"stocked {string.Join(',', s.Stocked.ToArray())}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"remaining {string.Join(',', s.Remaining.ToArray())}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"sells {string.Join(',', s.SellItemIds.ToArray())}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"sellPrices {string.Join(',', s.SellPrices.ToArray())}\n");
        }
    }
}
