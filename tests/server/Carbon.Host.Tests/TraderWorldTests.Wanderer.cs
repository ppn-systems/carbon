// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy.Trading;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The wandering trader through the real world (ADR-089).</summary>
public sealed partial class TraderWorldTests
{
    [Theory]
    [InlineData("wanderer", Carbon.Contracts.Items.TraderKind.None)]
    [InlineData("general", Carbon.Contracts.Items.TraderKind.General)]
    [InlineData("modded_fishmonger", Carbon.Contracts.Items.TraderKind.General)]
    public void KindOf_OnlyTheWandererHasNoKind(string profileId, Carbon.Contracts.Items.TraderKind expected) =>
        TraderStockMessage.KindOf(profileId).Should().Be(expected);

    private const int Window = 2 * 60 * 60;

    // Long enough for the once-a-second update to resolve every village site in notice range, four at a time.
    private const int SettleTicks = 30 * 12;

    [Theory]
    [OnEachProvider]
    public async Task Wanderer_Visit_TellsEachPlayerOnce_SellsOnly_KeepsSalesAndLeaves(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        await SeedGameplaySecretAsync(stores.GameplaySecrets).ConfigureAwait(true);
        (int fx, int fy) = MerchantFrontTile();
        PointOfInterest village = VillageNear(fx, fy);
        long arrives = NextVisit(village, 1_800_000_000L / Window);
        ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(arrives + 60));

        // A first boot finds where the trader stands, so the buyers below start within reach.
        RecordingOutboundSink scoutSink = new();
        AuthoritativeWorld scout = await CreateWorldAsync(stores.GameplaySecrets, stores.ChunkDeltas, database.Characters, stores.TraderStocks, scoutSink, time).ConfigureAwait(true);
        scout.TryEnterWorld(Conn, Character("Scout", fx, fy, gold: 0)).Status.Should().Be(OpStatus.Ok);
        Step(scout, SettleTicks);
        EntitySpawnSnapshot stands = scoutSink.Spawns.First(s => s.Snapshot.ArchetypeId == WanderingTraderNpc.ArchetypeId).Snapshot;
        (int bx, int by) = ((int)(stands.PositionX / 32f), (int)(stands.PositionY / 32f));
        uint ore = scout.Economy!.Items.ResolveId("iron_ore");

        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = await CreateWorldAsync(stores.GameplaySecrets, stores.ChunkDeltas, database.Characters, stores.TraderStocks, sink, time).ConfigureAwait(true);
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        world.TryEnterWorld(Conn, Character("Buyer", bx, by, gold: 50_000, new ItemSlot(ore, 5))).Status.Should().Be(OpStatus.Ok);
        world.TryEnterWorld(Conn + 1, Character("Far", village.TileX + 450, village.TileY, gold: 0)).Status.Should().Be(OpStatus.Ok);
        Step(world, SettleTicks);

        Told(sink, Conn, SystemNoticeKind.WanderingTraderArrived, village).Should().Be(1);
        Told(sink, Conn, SystemNoticeKind.WanderingTraderLeaving, village).Should().Be(0);
        Told(sink, Conn + 1, SystemNoticeKind.WanderingTraderArrived, village).Should().Be(0, "450 tiles is out of range");

        // A player who enters mid-visit is told once.
        world.TryEnterWorld(Conn + 2, Character("Late", fx, fy, gold: 0)).Status.Should().Be(OpStatus.Ok);
        Step(world, SettleTicks);
        Told(sink, Conn + 2, SystemNoticeKind.WanderingTraderArrived, village).Should().Be(1);
        Told(sink, Conn, SystemNoticeKind.WanderingTraderArrived, village).Should().Be(1);

        ulong wanderer = WandererIn(sink);
        (await Run(world, world.Trade.SubmitTraderOpenAsync(Conn, wanderer))).Should().Be(OpStatus.Ok);
        TraderStockSnapshot stock = sink.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
        stock.SellItemIds.IsEmpty.Should().BeTrue("the wandering trader quotes no buyback");
        stock.ItemIds.Length.Should().Be(5);
        stock.SecondsUntilRestock.Should().BeLessThanOrEqualTo(WanderingSchedule.VisitSeconds, "the window counts down to departure");

        WorldMutationOutcome sell = await RunOutcome(world, world.Trade.SubmitTraderSellBatchAsync(Conn, wanderer, [0], [(ushort)ore], [5], 25));
        TraderBatchReceipt.Unpack(sell.Revision).Error.Should().Be(TradeBatchError.NotSellable);

        // Buy out the first slot.
        ushort all = stock.Remaining.Span[0];
        (await Run(world, BuyLine(world, wanderer, stock, 0, all, stock.Epoch))).Should().Be(OpStatus.Ok);
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        RecordingOutboundSink sink2 = new();
        AuthoritativeWorld restarted = await CreateWorldAsync(stores.GameplaySecrets, stores.ChunkDeltas, database.Characters, stores.TraderStocks, sink2, time).ConfigureAwait(true);
        await restarted.InitializeFromStoreAsync().ConfigureAwait(true);
        restarted.TryEnterWorld(Conn, Character("Buyer2", bx, by, gold: 50_000)).Status.Should().Be(OpStatus.Ok);
        Step(restarted, SettleTicks);
        ulong again = WandererIn(sink2);
        (await Run(restarted, restarted.Trade.SubmitTraderOpenAsync(Conn, again))).Should().Be(OpStatus.Ok);
        TraderStockSnapshot reloaded = sink2.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
        reloaded.ItemIds.ToArray().Should().Equal(stock.ItemIds.ToArray());
        reloaded.Remaining.Span[0].Should().Be(0, "sold out stays sold out in the same visit");

        // Five minutes before departure.
        time.Advance(TimeSpan.FromSeconds(arrives + WanderingSchedule.VisitSeconds - 200 - time.GetUtcNow().ToUnixTimeSeconds()));
        Step(restarted, 60);
        Told(sink2, Conn, SystemNoticeKind.WanderingTraderLeaving, village).Should().Be(1);

        // The visit ends between two updates: the purchase that arrives first is refused and costs nothing.
        time.Advance(TimeSpan.FromSeconds(200));
        int wallets = sink2.WalletSyncs.Count;
        (await Run(restarted, BuyLine(restarted, again, reloaded, 1, 1, reloaded.Epoch))).Should().Be(OpStatus.NotFound);
        sink2.WalletSyncs.Count.Should().Be(wallets);
        Step(restarted, 60);
        sink2.Despawns.Should().Contain(d => d.ConnectionId == Conn && d.NetworkId == again, "the client closes the window of a despawned trader");

        // The next visit has new stock.
        long next = NextVisit(village, (arrives / Window) + 1);
        time.Advance(TimeSpan.FromSeconds(next + 60 - time.GetUtcNow().ToUnixTimeSeconds()));
        Step(restarted, 60);
        ulong third = sink2.Spawns.Last(s => s.Snapshot.ArchetypeId == WanderingTraderNpc.ArchetypeId).Snapshot.NetworkId;
        third.Should().NotBe(again);
        (await Run(restarted, restarted.Trade.SubmitTraderOpenAsync(Conn, third))).Should().Be(OpStatus.Ok);
        TraderStockSnapshot fresh = sink2.TraderStocks.Last(t => t.ConnectionId == Conn).Stock;
        fresh.Epoch.Should().Be(next / Window);
        fresh.Remaining.ToArray().Should().Equal(fresh.Stocked.ToArray());
    }

    [Fact]
    public async Task Wanderer_InItsLastMinutes_TellsOnlyThatItLeaves_WithTheMinutesLeft()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-wanderer-leaving-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            (int fx, int fy) = MerchantFrontTile();
            PointOfInterest village = VillageNear(fx, fy);
            long departs = NextVisit(village, 1_800_000_000L / Window) + WanderingSchedule.VisitSeconds;
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(departs - 299));

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            // Each comer is told once, on arriving; "0" minutes is less than one.
            (long SecondsLeft, string Minutes)[] comers = [(299, "5"), (61, "2"), (59, "0"), (20, "0")];
            for (int i = 0; i < comers.Length; i++)
            {
                ulong connection = Conn + (ulong)i;
                time.Advance(TimeSpan.FromSeconds(departs - comers[i].SecondsLeft - time.GetUtcNow().ToUnixTimeSeconds()));
                world.TryEnterWorld(connection, Character($"Comer{i}", fx, fy, gold: 0)).Status.Should().Be(OpStatus.Ok);
                Step(world, SettleTicks);

                Told(sink, connection, SystemNoticeKind.WanderingTraderArrived, village).Should().Be(0, "{0} s are left", comers[i].SecondsLeft);
                sink.SystemNotices.Where(n => n.Kind == SystemNoticeKind.WanderingTraderLeaving && n.Recipients.Contains(connection) &&
                        n.Args[0] == village.TileX.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .Select(static n => n.Args[2]).Should().Equal(comers[i].Minutes);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task Wanderer_VillageLoadedAfterTheVisit_HasNoTrader_AndQuietTicksDoNotAllocate()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-wanderer-gone-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync().ConfigureAwait(true);
            await SeedGameplaySecretAsync(factory).ConfigureAwait(true);
            (int fx, int fy) = MerchantFrontTile();
            PointOfInterest village = VillageNear(fx, fy);
            long arrives = NextVisit(village, 1_800_000_000L / Window);
            ManualClock time = new(DateTimeOffset.FromUnixTimeSeconds(arrives + WanderingSchedule.VisitSeconds));

            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = await CreateWorldAsync(factory, sink, time).ConfigureAwait(true);
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            world.TryEnterWorld(Conn, Character("Buyer", fx, fy, gold: 0)).Status.Should().Be(OpStatus.Ok);
            Step(world, SettleTicks);

            Told(sink, Conn, SystemNoticeKind.WanderingTraderArrived, village).Should().Be(0);
            sink.Spawns.Should().NotContain(s => s.Snapshot.ArchetypeId == WanderingTraderNpc.ArchetypeId);

            // Sites are cached now: an update with no visit near anyone allocates nothing.
            long quiet = 0;
            while (AnyVisitInRange(fx, fy, time.GetUtcNow().ToUnixTimeSeconds()))
            {
                time.Advance(TimeSpan.FromSeconds(Window));
            }

            for (int i = 0; i < 3; i++)
            {
                world.Wanderer.UpdateLocked((ulong)i);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1_000; i++)
            {
                world.Wanderer.UpdateLocked((ulong)i);
            }

            quiet = GC.GetAllocatedBytesForCurrentThread() - before;
            quiet.Should().Be(0);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    private static int Told(RecordingOutboundSink sink, ulong connection, SystemNoticeKind kind, PointOfInterest village) =>
        sink.SystemNotices.Count(n => n.Kind == kind && n.Recipients.Contains(connection) &&
            n.Args[0] == village.TileX.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
            n.Args[1] == village.TileY.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static ulong WandererIn(RecordingOutboundSink sink) =>
        sink.Spawns.First(s => s.Snapshot.ArchetypeId == WanderingTraderNpc.ArchetypeId).Snapshot.NetworkId;

    private static PointOfInterest VillageNear(int tileX, int tileY)
    {
        ProceduralWorldGenerator gen = new(Seed);
        return gen.Landmarks.GetSite(
            (int)Math.Floor(tileX / (double)PointOfInterestResolver.SiteSize),
            (int)Math.Floor(tileY / (double)PointOfInterestResolver.SiteSize));
    }

    private static GameplayKey ScheduleKey() => TestGameplayEntropy.Key(TraderWorldSecret).Derive(GameplayDomain.WanderingTrader, 0UL);

    // The arrival time of the village's first visit at or after a window, under the seeded secret.
    private static long NextVisit(PointOfInterest village, long window)
    {
        long arrives;
        while (!WanderingSchedule.TryGetVisit(ScheduleKey(), TraderKey.Of(village.TileX, village.TileY, TraderKey.WandererPost), window, Window, out arrives))
        {
            window++;
        }

        return arrives;
    }

    private static bool AnyVisitInRange(int tileX, int tileY, long now)
    {
        ProceduralWorldGenerator gen = new(Seed);
        for (int sy = -3; sy <= 3; sy++)
        {
            for (int sx = -3; sx <= 3; sx++)
            {
                PointOfInterest poi = gen.Landmarks.GetSite(
                    (int)Math.Floor(tileX / (double)PointOfInterestResolver.SiteSize) + sx,
                    (int)Math.Floor(tileY / (double)PointOfInterestResolver.SiteSize) + sy);
                if (poi.Type != PointOfInterestKind.None &&
                    WanderingSchedule.TryGetVisit(ScheduleKey(), TraderKey.Of(poi.TileX, poi.TileY, TraderKey.WandererPost), now / Window, Window, out long at) &&
                    now >= at && now < at + WanderingSchedule.VisitSeconds)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
