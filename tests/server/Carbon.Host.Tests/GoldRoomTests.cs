// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Gold that a held request brings in or gives back still fits when it settles, whatever else is earned meanwhile.</summary>
public sealed class GoldRoomTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Back = 9UL;
    private const long Gold = 1_000L;

    public enum Away
    {
        Online,
        Offline,
        EnteredAgain,
    }

    [Theory]
    [OnEachProvider(false, Away.Online)]
    [OnEachProvider(false, Away.Offline)]
    [OnEachProvider(false, Away.EnteredAgain)]
    [OnEachProvider(true, Away.Online)]
    public async Task SendMail_WhoseWalletFillsWhileHeld_KeepsRoomForWhatAFailureGivesBack(DatabaseProvider provider, bool commit, Away away)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        CharacterRecord ann = await f.JoinAsync(Ann, "Ann", Gold).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        if (!commit)
        {
            await f.BreakAsync("mails", "INSERT").ConfigureAwait(true);
        }

        // 100 of gold and 22 of postage leave the wallet.
        const long taken = 122L;
        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();
        Task pending = f.Mail.SendAsync(Ann, "Bob", string.Empty, 100L, []).AsTask();
        await f.UntilAsync(entered).ConfigureAwait(true);

        // A commit gives nothing back, but the room is kept until the outcome is known.
        long cap = FillWhileHeld(f.World, ann, away, taken);
        release.SetResult();
        await f.PumpAsync(pending).ConfigureAwait(true);

        await AssertSettled(f.World, ann.Id, away, away == Away.Offline ? Gold : commit ? cap - taken : cap, f.PumpAsync, f.SavedAsync).ConfigureAwait(true);
    }

    [Theory]
    [OnEachProvider(Away.Online)]
    [OnEachProvider(Away.Offline)]
    [OnEachProvider(Away.EnteredAgain)]
    public async Task MailClaim_WhoseWalletFillsWhileHeld_KeepsRoomForTheLettersGold(DatabaseProvider provider, Away away)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinAsync(Ann, "Ann", Gold).ConfigureAwait(true);
        CharacterRecord bob = await f.JoinAsync(Bob, "Bob", 5L).ConfigureAwait(true);
        (await f.SendAsync(Ann, "Bob", 100L).ConfigureAwait(true)).Should().Be(MailResultCode.Ok);
        long id = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().MailId;

        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();
        Task pending = f.Mail.CommandAsync(Bob, MailRequestKind.Claim, id).AsTask();
        await f.UntilAsync(entered).ConfigureAwait(true);
        long cap = FillWhileHeld(f.World, bob, away, 100L);
        release.SetResult();
        await f.PumpAsync(pending).ConfigureAwait(true);

        // Offline, the record written at prepare plus nothing earned since: the old balance and the letter.
        await AssertSettled(f.World, bob.Id, away, away == Away.Offline ? 105L : cap, f.PumpAsync, f.SavedAsync).ConfigureAwait(true);
    }

    [Theory]
    [OnEachProvider(AuctionRequestKind.Create)]
    [OnEachProvider(AuctionRequestKind.Buy)]
    public async Task Auction_WhoseWalletFillsBeforeAFailedCommit_GetsTheFeeOrThePriceBack(DatabaseProvider provider, AuctionRequestKind kind)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        CharacterRecord ann = await f.JoinAsync(Ann, "Ann", Gold, (0, new ItemSlot(f.Sword, 1, 7UL, 5f))).ConfigureAwait(true);
        CharacterRecord bob = await f.JoinAsync(Bob, "Bob", Gold).ConfigureAwait(true);
        long id = 0L;
        if (kind == AuctionRequestKind.Buy)
        {
            (await f.ListAsync(Ann, 0, 100L).ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);
            id = f.Sink.Own(Ann).Listings.Single().ListingId;
        }

        await f.Database.BreakAsync("characters", "UPDATE")
            .ConfigureAwait(true);
        (ulong actor, CharacterRecord record, long taken) = kind == AuctionRequestKind.Buy ? (Bob, bob, 100L) : (Ann, ann, 20L);
        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();
        Task pending = kind == AuctionRequestKind.Buy ? f.Command(Bob, kind, id, 100L) : f.Create(Ann, 0, 1_000L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        long cap = FillWhileHeld(f.World, record, Away.Online, taken);
        release.SetResult();
        await f.PumpAsync(pending).ConfigureAwait(true);
        f.Sink.Last(actor).Result.Should().Be(AuctionResultCode.StorageFailed);
        await f.Database.RepairAsync("characters").ConfigureAwait(true);

        await AssertSettled(f.World, record.Id, Away.Online, cap, f.PumpAsync, f.SavedAsync).ConfigureAwait(true);
    }

    [Theory]
    [OnEachProvider(Away.Online)]
    [OnEachProvider(Away.Offline)]
    public async Task AuctionClaim_WhoseWalletFillsWhileHeld_KeepsRoomForTheProceeds(DatabaseProvider provider, Away away)
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        CharacterRecord ann = await f.JoinAsync(Ann, "Ann", Gold, (0, new ItemSlot(f.Sword, 1, 7UL, 5f))).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob", Gold).ConfigureAwait(true);
        (await f.ListAsync(Ann, 0, 1_000L).ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);
        long id = f.Sink.Own(Ann).Listings.Single().ListingId;
        (await f.RunAsync(Bob, AuctionRequestKind.Buy, id, 1_000L).ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);
        long before = f.Gold(Ann);

        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();
        Task pending = f.Command(Ann, AuctionRequestKind.Claim, id);
        await f.UntilAsync(entered).ConfigureAwait(true);

        // 1000 less 5% tax.
        long cap = FillWhileHeld(f.World, ann, away, 950L);
        release.SetResult();
        await f.PumpAsync(pending).ConfigureAwait(true);

        await AssertSettled(f.World, ann.Id, away, away == Away.Offline ? before + 950L : cap, f.PumpAsync, f.SavedAsync).ConfigureAwait(true);
    }

    [Theory]
    [OnEachProvider(false, Away.Online)]
    [OnEachProvider(false, Away.Offline)]
    [OnEachProvider(true, Away.Online)]
    public async Task GuildDonation_WhoseWalletFillsWhileHeld_KeepsRoomForWhatAFailureGivesBack(DatabaseProvider provider, bool commit, Away away)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        CharacterRecord ann = await f.JoinWorldAsync(Ann, "Ann", Gold).ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        long before = f.Gold(Ann);
        if (!commit)
        {
            await f.Database.BreakAsync("guilds", "UPDATE")
                .ConfigureAwait(true);
        }

        (Task entered, TaskCompletionSource release) = f.Vault.HoldNextCommit();
        Task pending = f.Start(Ann, GuildVaultAction.Donate, gold: 200L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        long cap = FillWhileHeld(f.World, ann, away, 200L);
        release.SetResult();
        await f.PumpAsync(pending).ConfigureAwait(true);
        if (!commit)
        {
            await f.Database.RepairAsync("guilds").ConfigureAwait(true);
        }

        long expected = commit ? cap - 200L : away == Away.Offline ? before : cap;
        await AssertSettled(f.World, ann.Id, away, expected, t => f.PumpAsync(t), f.SavedAsync).ConfigureAwait(true);
    }

    /// <summary>
    /// Earns all the gold the wallet of the held character still takes, which is everything but <paramref name="kept"/>.
    /// Offline, the character only leaves. Returns the wallet cap.
    /// </summary>
    private static long FillWhileHeld(WorldDirectory world, CharacterRecord record, Away away, long kept)
    {
        PlayerState state = Find(world, record.Id);
        long cap = state.Wallet.GoldCap;
        if (away != Away.Online)
        {
            world.LeaveWorld(state.Session.ConnectionId).Should().BeTrue();
            if (away == Away.Offline)
            {
                return cap;
            }

            world.TryGetPendingCharacterSnapshot(record.Id, out CharacterRecord? pending).Should().BeTrue();
            // No tick runs before the gold is earned: the room is there as soon as the character is.
            world.TryEnterWorld(Back, pending!).Status.Should().Be(OpStatus.Ok);
            state = Find(world, record.Id);
        }

        Wallet wallet = state.Wallet;
        long room = cap - wallet.Gold - kept;
        wallet.TryCredit(CurrencyKind.Gold, room + 1L, CurrencyReason.Admin).IsOk.Should().BeFalse("the room is kept");
        wallet.TryCredit(CurrencyKind.Gold, room, CurrencyReason.Admin).IsOk.Should().BeTrue();
        return cap;
    }

    private static async Task AssertSettled(
        WorldDirectory world,
        Guid characterId,
        Away away,
        long expected,
        Func<Task, Task> pump,
        Func<Guid, Task<(System.Collections.Generic.Dictionary<int, ItemSlot> Bag, long Gold)>> saved)
    {
        if (away != Away.Offline)
        {
            PlayerState state = Find(world, characterId);
            state.Wallet.Gold.Should().Be(expected);
            state.Wallet.ReservedGold.Should().Be(0L);

            // Saved again on leave, so memory and the row can be compared whether or not anything else marked it dirty.
            world.LeaveWorld(state.Session.ConnectionId).Should().BeTrue();
        }

        await pump(world.FlushDirtyPersistenceAsync()).ConfigureAwait(true);
        (await saved(characterId).ConfigureAwait(true)).Gold.Should().Be(expected);
    }

    private static PlayerState Find(WorldDirectory world, Guid characterId) =>
        world.DefaultWorld.Players.Values.Single(p => p.SourceCharacter.Id == characterId);
}
