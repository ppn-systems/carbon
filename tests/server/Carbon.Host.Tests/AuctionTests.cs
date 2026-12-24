// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>The auction house end to end on a real database (ADR-086).</summary>
public sealed class AuctionTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;
    private const long Rich = 500_000_000L;
    private const AuctionResultCode Ok = AuctionResultCode.Ok;

    private readonly ITestOutputHelper _output;

    public AuctionTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [OnEachProvider(1L, 1L, 0L)]
    [OnEachProvider(1000L, 20L, 50L)]
    [OnEachProvider(100_000_000L, 2_000_000L, 5_000_000L)]
    public async Task SaleAndClaim_ConserveGoldExceptFeeAndTax_AndKeepEveryFieldOfTheItem(DatabaseProvider provider, long price, long fee, long tax)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        Guid ann = (await f.JoinAsync(Ann, "Ann", Rich, (0, sword)).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinAsync(Bob, "Bob", Rich).ConfigureAwait(true)).Id;

        (await f.ListAsync(Ann, 0, price).ConfigureAwait(true)).Should().Be(Ok);
        f.Bag(Ann).Should().BeEmpty();
        f.Gold(Ann).Should().Be(Rich - fee);
        AuctionListingRecord listing = (await f.SearchAsync(Bob).ConfigureAwait(true)).Listings.Should().ContainSingle().Subject;
        listing.Item.Should().Be(sword);
        listing.SellerName.Should().Be("Ann");

        (await f.RunAsync(Bob, AuctionRequestKind.Buy, listing.ListingId, price).ConfigureAwait(true)).Should().Be(Ok);
        f.Bag(Bob).Values.Should().Equal(sword);
        f.Gold(Bob).Should().Be(Rich - price);
        (await f.SavedAsync(bob).ConfigureAwait(true)).Gold.Should().Be(Rich - price);

        await f.SearchAsync(Ann).ConfigureAwait(true);
        f.Sink.Own(Ann).Claims.Should().ContainSingle().Which.Gold.Should().Be(price - tax);
        (await f.RunAsync(Ann, AuctionRequestKind.Claim, listing.ListingId).ConfigureAwait(true)).Should().Be(Ok);
        (await f.RunAsync(Ann, AuctionRequestKind.Claim, listing.ListingId).ConfigureAwait(true)).Should().Be(AuctionResultCode.ListingGone);

        (f.Gold(Ann) + f.Gold(Bob)).Should().Be((2 * Rich) - fee - tax);
        (await f.SavedAsync(ann).ConfigureAwait(true)).Gold.Should().Be(Rich - fee + price - tax);
    }

    [Theory]
    [OnEachProvider(false)]
    [OnEachProvider(true)]
    public async Task ExpiredOrCancelledItem_ComesBackThroughTheClaimBox_WithEveryField(DatabaseProvider provider, bool cancel)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        await f.JoinAsync(Ann, "Ann", 100L, (0, sword)).ConfigureAwait(true);
        (await f.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(Ok);
        long id = f.Sink.Own(Ann).Listings.Single().ListingId;

        if (cancel)
        {
            (await f.RunAsync(Ann, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(Ok);
        }
        else
        {
            f.Time.Now = f.Time.Now.AddHours(48);
            (await f.SearchAsync(Ann).ConfigureAwait(true)).Listings.Should().BeEmpty();
        }

        f.Sink.Own(Ann).Claims.Should().ContainSingle().Which.Item.Should().Be(sword);
        f.Bag(Ann).Should().BeEmpty();
        (await f.RunAsync(Ann, AuctionRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(Ok);
        f.Bag(Ann).Values.Should().Equal(sword);
        f.Gold(Ann).Should().Be(98L, "the fee is never refunded");
    }

    [Theory]
    [OnEachProvider]
    public async Task TwoBuyersAtOnce_ExactlyOneGetsTheItem(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await ListedSwordAsync(f).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob", 1000L).ConfigureAwait(true);
        await f.JoinAsync(Cid, "Cid", 1000L).ConfigureAwait(true);

        await f.PumpAsync(Task.WhenAll(f.Command(Bob, AuctionRequestKind.Buy, id, 100L), f.Command(Cid, AuctionRequestKind.Buy, id, 100L))).ConfigureAwait(true);
        f.Step(2);

        AuctionResultCode[] results = [f.Sink.Last(Bob).Result, f.Sink.Last(Cid).Result];
        results.Should().ContainSingle(r => r == Ok);
        results.Should().ContainSingle(r => r == AuctionResultCode.ListingGone, "either buyer may be first");
        (f.Bag(Bob).Count + f.Bag(Cid).Count).Should().Be(1);
        (f.Gold(Bob) + f.Gold(Cid)).Should().Be(1900L);
    }

    [Theory]
    [OnEachProvider]
    public async Task BuyerAgainstCancel_EndsInExactlyOneOutcome(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await ListedSwordAsync(f).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob", 1000L).ConfigureAwait(true);
        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();

        Task buy = f.Command(Bob, AuctionRequestKind.Buy, id, 100L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        (await f.RunAsync(Ann, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(Ok);
        release.SetResult();
        await f.PumpAsync(buy).ConfigureAwait(true);
        f.Step(2);

        f.Sink.Last(Bob).Result.Should().Be(AuctionResultCode.ListingGone);
        f.Gold(Bob).Should().Be(1000L);
        f.Bag(Bob).Should().BeEmpty();
        f.Sink.Own(Ann).Claims.Should().ContainSingle().Which.Gold.Should().Be(0L);
    }

    [Theory]
    [OnEachProvider]
    public async Task BuyerAgainstExpiry_EndsInExactlyOneOutcome(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await ListedSwordAsync(f).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob", 1000L).ConfigureAwait(true);
        f.Time.Now = f.Time.Now.AddHours(48).AddSeconds(-1);
        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();

        Task buy = f.Command(Bob, AuctionRequestKind.Buy, id, 100L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        f.Time.Now = f.Time.Now.AddSeconds(1);
        await f.SearchAsync(Ann).ConfigureAwait(true);
        release.SetResult();
        await f.PumpAsync(buy).ConfigureAwait(true);
        f.Step(2);

        f.Sink.Last(Bob).Result.Should().Be(AuctionResultCode.ListingGone);
        f.Gold(Bob).Should().Be(1000L);
        f.Bag(Bob).Should().BeEmpty();
        f.Sink.Own(Ann).Claims.Should().ContainSingle().Which.Item.IsEmpty.Should().BeFalse();
    }

    public static TheoryData<DatabaseProvider, AuctionRequestKind, string, string> CommitSteps()
    {
        (AuctionRequestKind Action, string Write, string Table)[] steps =
        [
            (AuctionRequestKind.Create, "INSERT", "auction_listings"),
            (AuctionRequestKind.Create, "UPDATE", "characters"),
            (AuctionRequestKind.Buy, "UPDATE", "auction_listings"),
            (AuctionRequestKind.Buy, "INSERT", "auction_claims"),
            (AuctionRequestKind.Buy, "UPDATE", "characters"),
            (AuctionRequestKind.Cancel, "UPDATE", "auction_listings"),
            (AuctionRequestKind.Cancel, "INSERT", "auction_claims"),
            (AuctionRequestKind.Claim, "UPDATE", "auction_claims"),
            (AuctionRequestKind.Claim, "UPDATE", "characters"),
        ];
        TheoryData<DatabaseProvider, AuctionRequestKind, string, string> data = new();
        foreach (DatabaseProvider provider in TestDatabase.Enabled)
        {
            foreach ((AuctionRequestKind action, string write, string table) in steps)
            {
                data.Add(provider, action, write, table);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CommitSteps))]
    public async Task Commit_FailingAtAnyStep_LeavesItemAndGoldAsBefore(
        DatabaseProvider provider, AuctionRequestKind action, string write, string table)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot second = new(f.Sword, 1, 77UL, 5f);
        Guid ann = (await f.JoinAsync(Ann, "Ann", 1000L, (0, Fancy(f)), (1, second)).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinAsync(Bob, "Bob", 1000L).ConfigureAwait(true)).Id;
        (await f.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(Ok);
        long id = f.Sink.Own(Ann).Listings.Single().ListingId;
        ulong actor = action == AuctionRequestKind.Buy ? Bob : Ann;
        if (action == AuctionRequestKind.Claim)
        {
            (await f.RunAsync(Ann, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(Ok);
        }

        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        Dictionary<int, ItemSlot> annBag = f.Bag(Ann);
        long annGold = f.Gold(Ann);
        string before = await TablesAsync(f).ConfigureAwait(true);
        await f.Database.BreakAsync(table, write).ConfigureAwait(true);

        AuctionResultCode result = action == AuctionRequestKind.Create
            ? await f.ListAsync(Ann, 1, 500L).ConfigureAwait(true)
            : await f.RunAsync(actor, action, id, 100L).ConfigureAwait(true);
        await f.Database.RepairAsync(table).ConfigureAwait(true);
        f.Step(2);

        result.Should().Be(AuctionResultCode.StorageFailed);
        f.Bag(Ann).Should().Equal(annBag);
        f.Gold(Ann).Should().Be(annGold);
        f.Bag(Bob).Should().BeEmpty();
        f.Gold(Bob).Should().Be(1000L);

        // The restart view: what the database holds, before and after a later flush.
        await AssertSavedAsync().ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await AssertSavedAsync().ConfigureAwait(true);

        async Task AssertSavedAsync()
        {
            (Dictionary<int, ItemSlot> bag, long gold) = await f.SavedAsync(ann).ConfigureAwait(true);
            bag.Should().Equal(annBag);
            gold.Should().Be(annGold);
            (await f.SavedAsync(bob).ConfigureAwait(true)).Should().BeEquivalentTo((new Dictionary<int, ItemSlot>(), 1000L));
            (await TablesAsync(f).ConfigureAwait(true)).Should().Be(before);
        }
    }

    [Theory]
    [OnEachProvider(AuctionRequestKind.Create)]
    [OnEachProvider(AuctionRequestKind.Buy)]
    public async Task Commit_WhoseAnswerIsLost_IsFoundInTheDatabase_AndCounts(DatabaseProvider provider, AuctionRequestKind action)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await ListedSwordAsync(f).ConfigureAwait(true);
        Guid bob = (await f.JoinAsync(Bob, "Bob", 1000L, (0, Fancy(f))).ConfigureAwait(true)).Id;
        f.Store.LoseTheAnswer = true;

        AuctionResultCode result = action == AuctionRequestKind.Create
            ? await f.ListAsync(Bob, 0, 100L).ConfigureAwait(true)
            : await f.RunAsync(Bob, action, id, 100L).ConfigureAwait(true);
        f.Step(2);

        result.Should().Be(Ok);
        (int items, long gold) = action == AuctionRequestKind.Create ? (0, 998L) : (2, 900L);
        f.Bag(Bob).Should().HaveCount(items);
        f.Gold(Bob).Should().Be(gold);
        (await f.SavedAsync(bob).ConfigureAwait(true)).Gold.Should().Be(gold);
    }

    [Theory]
    [OnEachProvider]
    public async Task OlderSaveInFlight_IsWaitedFor_SoItCannotBringBackTheSoldItem(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinAsync(Ann, "Ann", 100L, (0, Fancy(f))).ConfigureAwait(true)).Id;
        f.World.DefaultWorld.MarkPlayerDirtyForTransfer(Ann);
        (Task entered, TaskCompletionSource release) = f.Characters.HoldNextSave();
        Task flush = f.World.FlushDirtyPersistenceAsync();
        await entered.ConfigureAwait(true);

        Task create = f.Create(Ann, 0, 100L);
        for (int i = 0; i < 50; i++)
        {
            f.Step(1);
            await Task.Delay(2).ConfigureAwait(true);
        }

        create.IsCompleted.Should().BeFalse("the commit must wait for the older save");
        release.SetResult();
        await flush.ConfigureAwait(true);
        await f.PumpAsync(create).ConfigureAwait(true);

        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider(false)]
    [OnEachProvider(true)]
    public async Task LogoutWhileABuyCommits_NeverLosesOrDoublesTheItemOrTheGold(DatabaseProvider provider, bool commitFails)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await ListedSwordAsync(f).ConfigureAwait(true);
        Guid bob = (await f.JoinAsync(Bob, "Bob", 1000L).ConfigureAwait(true)).Id;
        if (commitFails)
        {
            await f.Database.BreakAsync("auction_claims", "INSERT").ConfigureAwait(true);
        }

        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();
        Task buy = f.Command(Bob, AuctionRequestKind.Buy, id, 100L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        f.World.LeaveWorld(Bob);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        release.SetResult();
        await f.PumpAsync(buy).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        (Dictionary<int, ItemSlot> bag, long gold) = await f.SavedAsync(bob).ConfigureAwait(true);
        bag.Should().HaveCount(commitFails ? 0 : 1);
        gold.Should().Be(commitFails ? 1000L : 900L);
    }

    [Theory]
    [OnEachProvider]
    public async Task ListingThatExpiredWhileTheServerWasOff_IsInTheClaimBoxAfterTheRestart(DatabaseProvider provider)
    {
        GuildVaultFixture.Clock clock = new();
        using AuctionFixture first = await AuctionFixture.CreateAsync(provider, time: clock).ConfigureAwait(true);
        CharacterRecord ann = await first.JoinAsync(Ann, "Ann", 100L, (0, Fancy(first))).ConfigureAwait(true);
        (await first.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(Ok);
        await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        clock.Now = clock.Now.AddDays(5);
        using AuctionFixture second = await AuctionFixture.CreateAsync(provider, first.Database, clock).ConfigureAwait(true);
        second.Enter(Ann, (await second.Stores.Characters.FindByIdAsync(ann.Id).ConfigureAwait(true))!);

        (await second.SearchAsync(Ann).ConfigureAwait(true)).Total.Should().Be(0);
        AuctionClaimRecord claim = second.Sink.Own(Ann).Claims.Should().ContainSingle().Subject;
        second.Sink.Own(Ann).Listings.Should().BeEmpty();
        (await second.RunAsync(Ann, AuctionRequestKind.Claim, claim.ListingId).ConfigureAwait(true)).Should().Be(Ok);
        second.Bag(Ann).Values.Should().Equal(Fancy(second));
    }

    [Theory]
    [OnEachProvider]
    public async Task Claim_IntoAFullBag_IsRefused_AndTheItemStaysInTheClaimBox(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        (int, ItemSlot)[] full = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Select(i => (i, new ItemSlot(f.Sword, 1, (ulong)(100 + i), 5f)))];
        await f.JoinAsync(Ann, "Ann", 100L, full).ConfigureAwait(true);
        (await f.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(Ok);
        long id = f.Sink.Own(Ann).Listings.Single().ListingId;
        await f.JoinAsync(Bob, "Bob", 1000L, full).ConfigureAwait(true);
        (await f.RunAsync(Bob, AuctionRequestKind.Buy, id, 100L).ConfigureAwait(true)).Should().Be(AuctionResultCode.BagFull);
        f.Gold(Bob).Should().Be(1000L);

        // Ann fills the freed slot again by listing and cancelling: the bag is full once the first item tries to return.
        (await f.RunAsync(Ann, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(Ok);
        f.World.DefaultWorld.TrySnapshotAndLeaveForTransfer(Ann, out CharacterRecord? left, out _, out _).Should().BeTrue();
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        Carbon.Items.Serialization.InventoryBinaryCodec.TryDeserializeInto(left!.InventoryBlob, bag).Should().BeTrue();
        bag.SetSlot(0, new ItemSlot(f.Sword, 1, 999UL, 5f));
        f.Enter(Ann, left with { InventoryBlob = Carbon.Items.Serialization.InventoryBinaryCodec.Serialize(bag) });

        (await f.RunAsync(Ann, AuctionRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(AuctionResultCode.BagFull);
        f.Bag(Ann).Should().HaveCount(PlayerInventoryLayout.BagLimit);
        (await f.Stores.Auction.FindClaimAsync(left.Id, id).ConfigureAwait(true)).Should().NotBeNull();
    }

    [Theory]
    [OnEachProvider]
    public async Task Refusals_ChangeNothing(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot meat = new(f.Economy.Items.ResolveId("raw_meat"), 3);
        ItemSlot stamped = new(f.Log, 1, 0UL, 0f, 0, 60f);
        Guid account = Guid.NewGuid();
        CharacterRecord seller = await f.CreateCharacterAsync("Ann", 1000L, account, 0, (0, Fancy(f)), (1, meat), (2, stamped)).ConfigureAwait(true);
        f.Enter(Ann, seller);
        f.Enter(Cid, await f.CreateCharacterAsync("Cid", 1000L, account).ConfigureAwait(true));

        (await f.ListAsync(Ann, 0, 0L).ConfigureAwait(true)).Should().Be(AuctionResultCode.PriceOutOfRange);
        (await f.ListAsync(Ann, 0, 100_000_001L).ConfigureAwait(true)).Should().Be(AuctionResultCode.PriceOutOfRange);
        (await f.ListAsync(Ann, 1, 10L).ConfigureAwait(true)).Should().Be(AuctionResultCode.NotSellable);
        (await f.ListAsync(Ann, 2, 10L).ConfigureAwait(true)).Should().Be(AuctionResultCode.NotSellable);
        // Slots past the bag are the worn equipment.
        (await f.ListAsync(Ann, PlayerInventoryLayout.BagLimit, 10L).ConfigureAwait(true)).Should().Be(AuctionResultCode.Invalid);
        await f.PumpAsync(f.Auction.CreateAsync(Ann, 0, (ushort)f.Log, 1, 10L).AsTask()).ConfigureAwait(true);
        f.Sink.Last(Ann).Result.Should().Be(AuctionResultCode.SlotChanged);
        (await f.ListAsync(Ann, 0, 100_000_000L).ConfigureAwait(true)).Should().Be(AuctionResultCode.NotEnoughGold);
        f.Bag(Ann).Should().HaveCount(3);
        f.Gold(Ann).Should().Be(1000L);

        (await f.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(Ok);
        long id = f.Sink.Own(Ann).Listings.Single().ListingId;
        (await f.RunAsync(Cid, AuctionRequestKind.Buy, id, 100L).ConfigureAwait(true)).Should().Be(AuctionResultCode.OwnListing);
        (await f.RunAsync(Cid, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(AuctionResultCode.ListingGone);
        f.Gold(Cid).Should().Be(1000L);

        await f.JoinAsync(Bob, "Bob", 1000L).ConfigureAwait(true);
        (await f.RunAsync(Bob, AuctionRequestKind.Buy, id, 99L).ConfigureAwait(true)).Should().Be(AuctionResultCode.PriceChanged);
        f.Gold(Bob).Should().Be(1000L);
        (await f.Stores.Auction.FindAsync(id).ConfigureAwait(true)).Should().NotBeNull();
    }

    [Theory]
    [OnEachProvider]
    public async Task EveryAction_AwayFromTheAuctioneer_IsRefused(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await ListedSwordAsync(f).ConfigureAwait(true);
        CharacterRecord far = await f.CreateCharacterAsync("Far", 1000L, tilesAway: 10, bag: [(0, Fancy(f))]).ConfigureAwait(true);
        f.Enter(Bob, far);

        (await f.ListAsync(Bob, 0, 10L).ConfigureAwait(true)).Should().Be(AuctionResultCode.OutOfReach);
        (await f.RunAsync(Bob, AuctionRequestKind.Buy, id, 100L).ConfigureAwait(true)).Should().Be(AuctionResultCode.OutOfReach);
        (await f.RunAsync(Bob, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(AuctionResultCode.OutOfReach);
        f.Bag(Bob).Should().ContainSingle();
        f.Gold(Bob).Should().Be(1000L);

        // A claim is refused away from the auctioneer too.
        (await f.RunAsync(Ann, AuctionRequestKind.Cancel, id).ConfigureAwait(true)).Should().Be(Ok);
        f.World.DefaultWorld.TrySnapshotAndLeaveForTransfer(Ann, out CharacterRecord? ann, out _, out _).Should().BeTrue();
        f.Enter(Ann, ann! with { PositionX = far.PositionX });
        (await f.RunAsync(Ann, AuctionRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(AuctionResultCode.OutOfReach);
        f.Bag(Ann).Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider]
    public async Task TheEleventhListing_IsRefused_AndKeepsItemAndFee(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        (int, ItemSlot)[] bag = [.. Enumerable.Range(0, 11).Select(i => (i, new ItemSlot(f.Sword, 1, (ulong)(100 + i), 5f)))];
        await f.JoinAsync(Ann, "Ann", 100L, bag).ConfigureAwait(true);
        for (int i = 0; i < 10; i++)
        {
            (await f.ListAsync(Ann, i, 50L).ConfigureAwait(true)).Should().Be(Ok);
        }

        (await f.ListAsync(Ann, 10, 50L).ConfigureAwait(true)).Should().Be(AuctionResultCode.TooManyListings);
        f.Step(2);
        f.Bag(Ann).Should().ContainSingle();
        f.Gold(Ann).Should().Be(90L);
    }

    [Theory]
    [OnEachProvider]
    public async Task Migration0035_RunsTwice_AndUpgradesAnOlderDatabase(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.ExecuteSqlAsync("""
            DROP TABLE auction_listings;
            DROP TABLE auction_claims;
            ALTER TABLE guild_vault_slots DROP COLUMN sockets;
            DELETE FROM schema_migrations WHERE id IN ('0035_auction_house', '0039_gem_sockets');
            """).ConfigureAwait(true);

        await f.Stores.Migrator.MigrateAsync().ConfigureAwait(true);
        await f.Stores.Migrator.MigrateAsync().ConfigureAwait(true);

        (await f.Stores.Auction.SearchAsync(AuctionFixture.Everything(), 0L).ConfigureAwait(true)).Total.Should().Be(0);
    }

    [Theory]
    [OnEachProvider]
    public async Task Search_Over20000Listings_PagesFiltersAndSorts_OffTheTickThread(DatabaseProvider provider)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinAsync(Ann, "Ann").ConfigureAwait(true);
        long expires = f.Time.Now.AddHours(1).ToUnixTimeMilliseconds();
        string operationId = provider == DatabaseProvider.Sqlite ? "'op' || i" : "gen_random_uuid()";
        await f.ExecuteSqlAsync($"""
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 20000)
            INSERT INTO auction_listings (listing_id, created_op, state, seller_id, seller_account, seller_name, category, tier, price,
                expires_at_ms, item_id, quantity, instance_id, durability, upgrade_level, freshness_seconds, enchant_lines, enchant_count)
            SELECT i, {operationId}, 0, '{Guid.NewGuid():D}', '{Guid.NewGuid():D}', 'Seller', i % 4, i % 5, 20001 - i, {expires} + i,
                1 + (i % 50), 1, 0, 0, 0, 0, 0, 0 FROM n;
            """).ConfigureAwait(true);
        AuctionFilter filter = new(3, AuctionLimits.Any, AuctionLimits.Any, AuctionSort.PriceAscending, []);
        await f.SearchAsync(Ann).ConfigureAwait(true);

        Stopwatch watch = Stopwatch.StartNew();
        AuctionSearchResult page = await f.Stores.Auction.SearchAsync(filter, f.Time.Now.ToUnixTimeMilliseconds()).ConfigureAwait(true);
        watch.Stop();
        _output.WriteLine($"Page 4 of 20000 listings by price: {watch.Elapsed.TotalMilliseconds:F1} ms");
        watch.Restart();
        AuctionSearchResult narrow = await f.Stores.Auction.SearchAsync(
            new AuctionFilter(0, 1, 2, AuctionSort.PriceDescending, [8, 18, 28]), f.Time.Now.ToUnixTimeMilliseconds()).ConfigureAwait(true);
        watch.Stop();
        _output.WriteLine($"Filtered by category, tier and item ids: {watch.Elapsed.TotalMilliseconds:F1} ms ({narrow.Total} matches)");

        page.Total.Should().Be(20000);
        page.Listings.Select(l => l.Price).Should().Equal(Enumerable.Range(61, 20).Select(i => (long)i));
        narrow.Listings.Should().NotBeEmpty().And.OnlyContain(l => l.Category == 1 && l.Tier == 2);
        narrow.Listings.Select(l => l.Price).Should().BeInDescendingOrder();
        f.Store.CallsUnderTheWorldLock.Should().Be(0);
    }

    private static ItemSlot Fancy(AuctionFixture f) => new(f.Sword, 1, 4242UL, 7.5f, 3, 0f, new ItemEnchantments(0x0102030405UL, 2), new ItemSockets(0x0401));

    private static async Task<long> ListedSwordAsync(AuctionFixture f)
    {
        await f.JoinAsync(Ann, "Ann", 100L, (0, Fancy(f))).ConfigureAwait(true);
        (await f.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(Ok);
        return f.Sink.Own(Ann).Listings.Single().ListingId;
    }

    private static async Task<string> TablesAsync(AuctionFixture f)
    {
        long listings = await f.ScalarAsync("SELECT COUNT(*) * 1000 + COALESCE(SUM(state), 0) FROM auction_listings;").ConfigureAwait(true);
        long claims = await f.ScalarAsync("SELECT COUNT(*) * 1000 + COUNT(claimed_op) FROM auction_claims;").ConfigureAwait(true);
        return $"{listings}/{claims}";
    }
}
