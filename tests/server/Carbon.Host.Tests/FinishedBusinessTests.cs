// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Host.Lifecycle;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Finished business of the auction and of the mail is kept for 7 days; what is not collected, for ever (ADR-175 D6).</summary>
public sealed class FinishedBusinessTests
{
    private const long Hour = 3_600_000L;
    private const long Day = 24L * Hour;
    private static readonly long s_start = ManualClock.DefaultStart.ToUnixTimeMilliseconds();
    private static readonly ItemSlot s_item = new(1U, 1);

    [Theory]
    [OnEachProvider]
    public async Task Sweep_AMonthAfterTheDeals_LeavesWhatIsOpenOrNotCollected(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord ann = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        CharacterRecord bob = await CharacterAsync(stores, "Bob").ConfigureAwait(true);

        // Sold and its gold collected, cancelled, run out, and one that is still for sale after the month.
        await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(1L, ann, s_start + (48L * Hour)), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Buy, bob, Listing(1L, ann, s_start + (48L * Hour)), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Claim, ann, Listing(1L, ann, 0L), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(2L, ann, s_start + (48L * Hour)), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Cancel, ann, Listing(2L, ann, s_start + (48L * Hour)), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(3L, ann, s_start + (48L * Hour)), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(4L, ann, s_start + (60L * Day)), s_start).ConfigureAwait(true);

        MailRecord letter = new(1L, ann.Id, "Ann", bob.Id, "Bob", "hi", 5L, [], s_start + (60L * Day));
        (await stores.Mail.SendAsync(new MailSendCommit(Guid.NewGuid(), ann, letter, 5, 5, s_start)).ConfigureAwait(true))
            .Should().Be(MailResultCode.Ok);
        (await stores.Mail.ClaimAsync(new MailClaimCommit(Guid.NewGuid(), bob, 1L, s_start)).ConfigureAwait(true))
            .Should().Be(MailResultCode.Ok);

        long later = s_start + (30L * Day);
        await stores.Auction.ExpireAsync(later).ConfigureAwait(true);
        await stores.Mail.ExpireAsync(later, 30L * Day).ConfigureAwait(true);
        await SweepAsync(stores, new ManualClock(ManualClock.DefaultStart + TimeSpan.FromDays(30))).ConfigureAwait(true);

        (await database.ScalarAsync("SELECT COUNT(*) FROM auction_listings").ConfigureAwait(true)).Should().Be(1L, "only one is open");
        (await database.ScalarAsync("SELECT COUNT(*) FROM auction_claims").ConfigureAwait(true)).Should().Be(2L, "two are not collected");
        (await database.ScalarAsync("SELECT COUNT(*) FROM mail_operations").ConfigureAwait(true)).Should().Be(0L);
    }

    [Theory]
    [OnEachProvider]
    public async Task Sweep_ARowOnItsSeventhDay_Stays(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord ann = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(1L, ann, s_start + Hour), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Cancel, ann, Listing(1L, ann, s_start + Hour), s_start).ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Claim, ann, Listing(1L, ann, 0L), s_start + Hour).ConfigureAwait(true);
        Guid sent = Guid.NewGuid();
        MailRecord letter = new(1L, ann.Id, "Ann", Guid.NewGuid(), "Bob", "hi", 0L, [], s_start + Day);
        (await stores.Mail.SendAsync(new MailSendCommit(sent, ann, letter, 5, 5, s_start + Hour)).ConfigureAwait(true))
            .Should().Be(MailResultCode.Ok);

        // Each of the three ended or was made one hour after the start; a millisecond before its seventh day is over.
        ManualClock clock = new(ManualClock.DefaultStart + TimeSpan.FromDays(7) + TimeSpan.FromHours(1) - TimeSpan.FromMilliseconds(1));
        await SweepAsync(stores, clock).ConfigureAwait(true);

        (await RowsAsync(database).ConfigureAwait(true)).Should().Be((1L, 1L, 1L));

        clock.Advance(TimeSpan.FromMilliseconds(1));
        await SweepAsync(stores, clock).ConfigureAwait(true);

        (await RowsAsync(database).ConfigureAwait(true)).Should().Be((0L, 0L, 0L));
    }

    [Theory]
    [OnEachProvider]
    public async Task Sweep_AClaimCollectedTodayAfterSixtyDays_CanStillBeAskedForByItsOperation(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord ann = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(1L, ann, s_start + Hour), s_start).ConfigureAwait(true);
        await stores.Auction.ExpireAsync(s_start + Hour).ConfigureAwait(true);
        ManualClock clock = new(ManualClock.DefaultStart + TimeSpan.FromDays(60));
        Guid collected = Guid.NewGuid();
        (await stores.Auction.CommitAsync(new AuctionCommit(
            collected, AuctionRequestKind.Claim, ann, Listing(1L, ann, 0L), ann.Id, ann.AccountId, 0L, 10,
            clock.Now.ToUnixTimeMilliseconds())).ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);

        await SweepAsync(stores, clock).ConfigureAwait(true);

        (await stores.Auction.IsCommittedAsync(collected).ConfigureAwait(true)).Should().BeTrue();
    }

    [Fact]
    public async Task Step_SweepsOnceAfterTheStart_ThenEverySixHours_AndTriesAgainAfterAFailure()
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        ManualClock clock = new(ManualClock.DefaultStart + TimeSpan.FromDays(8));
        RecordingLogger log = new();
        FinishedBusinessSweep sweep = new(stores.Auction, stores.Mail, log, clock);
        const string Operations = "SELECT COUNT(*) FROM mail_operations";
        Task OldOperationAsync() => database.ExecuteAsync(
            $"INSERT INTO mail_operations (operation_id, at_ms) VALUES ('{Guid.NewGuid()}', {s_start})");

        await OldOperationAsync().ConfigureAwait(true);
        await StepAsync(sweep).ConfigureAwait(true);
        (await database.ScalarAsync(Operations).ConfigureAwait(true)).Should().Be(0L);

        await OldOperationAsync().ConfigureAwait(true);
        clock.Advance(FinishedBusinessSweep.Every - TimeSpan.FromSeconds(1));
        await StepAsync(sweep).ConfigureAwait(true);
        (await database.ScalarAsync(Operations).ConfigureAwait(true)).Should().Be(1L);

        await database.BreakAsync("mail_operations", "DELETE").ConfigureAwait(true);
        clock.Advance(TimeSpan.FromSeconds(1));
        await StepAsync(sweep).ConfigureAwait(true);
        log.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);

        await database.RepairAsync("mail_operations").ConfigureAwait(true);
        clock.Advance(FinishedBusinessSweep.Every);
        await StepAsync(sweep).ConfigureAwait(true);
        (await database.ScalarAsync(Operations).ConfigureAwait(true)).Should().Be(0L);
        log.Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task Step_OnceTheServerStops_BeginsNothing()
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        using CancellationTokenSource stop = new();
        await stop.CancelAsync().ConfigureAwait(true);
        FinishedBusinessSweep sweep = new(stores.Auction, stores.Mail, new RecordingLogger(), new ManualClock(), stop.Token);

        sweep.Step();

        sweep.Running.IsCompletedSuccessfully.Should().BeTrue();
    }

    private static Task StepAsync(FinishedBusinessSweep sweep)
    {
        sweep.Step();
        return Eventually.CompletesAsync(sweep.Running, "the sweep ends");
    }

    private static async Task SweepAsync(PersistenceStores stores, ManualClock clock) =>
        await StepAsync(new FinishedBusinessSweep(stores.Auction, stores.Mail, new RecordingLogger(), clock)).ConfigureAwait(true);

    private static async Task<(long Listings, long Claims, long Operations)> RowsAsync(TestDatabase database) => (
        await database.ScalarAsync("SELECT COUNT(*) FROM auction_listings").ConfigureAwait(true),
        await database.ScalarAsync("SELECT COUNT(*) FROM auction_claims").ConfigureAwait(true),
        await database.ScalarAsync("SELECT COUNT(*) FROM mail_operations").ConfigureAwait(true));

    private static AuctionListingRecord Listing(long id, CharacterRecord seller, long expiresAt) =>
        new(id, seller.Id, seller.AccountId, seller.Name, s_item, 0, 0, 10L, expiresAt);

    private static async Task DealAsync(
        PersistenceStores stores, AuctionRequestKind kind, CharacterRecord actor, AuctionListingRecord listing, long now) =>
        (await stores.Auction.CommitAsync(new AuctionCommit(
            Guid.NewGuid(), kind, actor, listing, actor.Id, actor.AccountId, kind == AuctionRequestKind.Buy ? 9L : 0L, 10, now))
            .ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);

    private static async Task<CharacterRecord> CharacterAsync(PersistenceStores stores, string name)
    {
        AccountRecord account = new(
            Guid.NewGuid(), name, name.ToUpperInvariant(), new PasswordVerifier(string.Empty), ManualClock.DefaultStart, IsBanned: false);
        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord character = new(
            Guid.NewGuid(), account.Id, name, 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], ManualClock.DefaultStart);
        (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
        return character;
    }
}
