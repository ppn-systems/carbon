// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Host.Lifecycle;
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

    [Fact]
    public async Task Sweep_AMonthAfterTheDeals_LeavesWhatIsOpenOrNotCollected()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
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

        stores.Read(static snap =>
        {
            long listings = 0;
            foreach (Carbon.Application.Data.Tables.Economy.AuctionListing _ in snap.Scan<long, Carbon.Application.Data.Tables.Economy.AuctionListing>())
            {
                listings++;
            }

            long claims = 0;
            foreach (Carbon.Application.Data.Tables.Economy.AuctionClaim _ in snap.Scan<long, Carbon.Application.Data.Tables.Economy.AuctionClaim>())
            {
                claims++;
            }

            return (listings, claims);
        }).Should().Be((1L, 2L));
    }

    [Fact]
    public async Task Sweep_ARowOnItsSeventhDay_Stays()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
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

        Rows(stores).Should().Be((0L, 1L, 1L));

        clock.Advance(TimeSpan.FromMilliseconds(1));
        await SweepAsync(stores, clock).ConfigureAwait(true);

        Rows(stores).Should().Be((0L, 0L, 0L));
    }

    [Fact]
    public async Task Step_SweepsOnceAfterTheStart_ThenEverySixHours_AndTriesAgainAfterAFailure()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        CharacterRecord ann = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        ManualClock clock = new(ManualClock.DefaultStart + TimeSpan.FromDays(8));
        RecordingLogger log = new();
        FinishedBusinessSweep sweep = new(stores.Auction, log, clock);
        async Task SeedClaimAsync(long id)
        {
            await DealAsync(stores, AuctionRequestKind.Create, ann, Listing(id, ann, s_start + Hour), s_start).ConfigureAwait(true);
            await DealAsync(stores, AuctionRequestKind.Cancel, ann, Listing(id, ann, s_start + Hour), s_start).ConfigureAwait(true);
            await DealAsync(stores, AuctionRequestKind.Claim, ann, Listing(id, ann, 0L), s_start + Hour).ConfigureAwait(true);
        }

        await SeedClaimAsync(1L).ConfigureAwait(true);
        await StepAsync(sweep).ConfigureAwait(true);
        Rows(stores).Claims.Should().Be(0L);

        await SeedClaimAsync(2L).ConfigureAwait(true);
        clock.Advance(FinishedBusinessSweep.Every - TimeSpan.FromSeconds(1));
        await StepAsync(sweep).ConfigureAwait(true);
        Rows(stores).Claims.Should().Be(1L);

        database.Break("auction_claims", "DELETE");
        clock.Advance(TimeSpan.FromSeconds(1));
        await StepAsync(sweep).ConfigureAwait(true);
        log.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);

        database.Repair();
        clock.Advance(FinishedBusinessSweep.Every);
        await StepAsync(sweep).ConfigureAwait(true);
        Rows(stores).Claims.Should().Be(0L);
        log.Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task Step_OnceTheServerStops_BeginsNothing()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        using CancellationTokenSource stop = new();
        await stop.CancelAsync().ConfigureAwait(true);
        FinishedBusinessSweep sweep = new(stores.Auction, new RecordingLogger(), new ManualClock(), stop.Token);

        sweep.Step();

        sweep.Running.IsCompletedSuccessfully.Should().BeTrue();
    }

    private static Task StepAsync(FinishedBusinessSweep sweep)
    {
        sweep.Step();
        return Eventually.CompletesAsync(sweep.Running, "the sweep ends");
    }

    private static async Task SweepAsync(CarbonDatabase stores, ManualClock clock) =>
        await StepAsync(new FinishedBusinessSweep(stores.Auction, new RecordingLogger(), clock)).ConfigureAwait(true);

    private static (long Listings, long Claims, long Mails) Rows(CarbonDatabase stores) => stores.Read(static snap =>
    {
        long listings = 0;
        foreach (Carbon.Application.Data.Tables.Economy.AuctionListing _ in snap.Scan<long, Carbon.Application.Data.Tables.Economy.AuctionListing>())
        {
            listings++;
        }

        long claims = 0;
        foreach (Carbon.Application.Data.Tables.Economy.AuctionClaim _ in snap.Scan<long, Carbon.Application.Data.Tables.Economy.AuctionClaim>())
        {
            claims++;
        }

        long mails = 0;
        foreach (Carbon.Application.Data.Tables.Economy.MailMessage _ in snap.Scan<long, Carbon.Application.Data.Tables.Economy.MailMessage>())
        {
            mails++;
        }

        return (listings, claims, mails);
    });

    private static AuctionListingRecord Listing(long id, CharacterRecord seller, long expiresAt) =>
        new(id, seller.Id, seller.AccountId, seller.Name, s_item, 0, 0, 10L, expiresAt);

    private static async Task DealAsync(
        CarbonDatabase stores, AuctionRequestKind kind, CharacterRecord actor, AuctionListingRecord listing, long now) =>
        (await stores.Auction.CommitAsync(new AuctionCommit(
            Guid.NewGuid(), kind, actor, listing, actor.Id, actor.AccountId, kind == AuctionRequestKind.Buy ? 9L : 0L, 10, now))
            .ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);

    private static async Task<CharacterRecord> CharacterAsync(CarbonDatabase stores, string name)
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
