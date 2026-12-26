// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Mail (ADR-110): goods and gold are moved once, whatever fails.</summary>
public sealed class MailTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const long Day = 86_400_000L;
    private const long Start = 1_000L;
    private const MailResultCode Ok = MailResultCode.Ok;

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task SendThenClaim_MovesEveryFieldOfTheItemsAndTheGold_AndDestroysOnlyThePostage(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        ItemSlot wood = new(f.Wood, 7, 0UL, 0f, 0, 0f, default, default);
        Guid ann = (await f.JoinAsync(Ann, "Ann", Start, (0, sword), (1, wood)).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinAsync(Bob, "Bob", 5L).ConfigureAwait(true)).Id;

        (await f.SendAsync(Ann, "bOB", 500L, "for you", 0, 1).ConfigureAwait(true)).Should().Be(Ok);

        // 20 + 2 * 30 + 2% of 500.
        f.Bag(Ann).Should().BeEmpty();
        f.Gold(Ann).Should().Be(Start - 500L - 90L);
        (await f.SavedAsync(ann).ConfigureAwait(true)).Gold.Should().Be(410L);
        f.Sink.Last(Bob).Request.Should().Be(MailRequestKind.Arrived);
        f.Sink.Last(Bob).Unread.Should().Be(1);

        MailRecord letter = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Should().ContainSingle().Subject;
        letter.SenderName.Should().Be("Ann");
        letter.Text.Should().Be("for you");
        letter.Gold.Should().Be(500L);
        letter.Items.Should().Equal(sword, wood);

        (await f.RunAsync(Bob, MailRequestKind.Claim, letter.MailId).ConfigureAwait(true)).Should().Be(Ok);
        (await f.RunAsync(Bob, MailRequestKind.Claim, letter.MailId).ConfigureAwait(true)).Should().Be(MailResultCode.MailGone);

        f.Bag(Bob).Values.Should().BeEquivalentTo([sword, wood]);
        f.Gold(Bob).Should().Be(505L);
        (await f.SavedAsync(bob).ConfigureAwait(true)).Bag.Values.Should().BeEquivalentTo([sword, wood]);
        f.Store.CallsUnderTheWorldLock.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task Send_WhenAnyWriteFails_MovesNothing(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        Guid ann = (await f.JoinAsync(Ann, "Ann", Start, (0, sword)).ConfigureAwait(true)).Id;
        await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);

        foreach ((string table, string operation) in new[]
        {
            ("mail_operations", "INSERT"), ("mail_send_days", "INSERT"), ("mail_boxes", "INSERT"), ("mails", "INSERT"), ("characters", "UPDATE"),
        })
        {
            await f.BreakAsync(table, operation).ConfigureAwait(true);

            (await f.SendAsync(Ann, "Bob", 100L, string.Empty, 0).ConfigureAwait(true)).Should().Be(MailResultCode.StorageFailed, table);

            await f.RepairAsync(table).ConfigureAwait(true);
            f.Bag(Ann).Should().Equal(new Dictionary<int, ItemSlot> { [0] = sword }, table);
            f.Gold(Ann).Should().Be(Start, table);
            (await f.SavedAsync(ann).ConfigureAwait(true)).Gold.Should().Be(Start, table);
            (await f.ScalarAsync("SELECT COUNT(*) FROM mails").ConfigureAwait(true)).Should().Be(0L, table);
        }

        (await f.SendAsync(Ann, "Bob", 100L, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails").ConfigureAwait(true)).Should().Be(1L);
        (await f.ScalarAsync("SELECT sent FROM mail_send_days").ConfigureAwait(true)).Should().Be(1L);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task Claim_WhenAnyWriteFails_GivesNothing_AndTheLetterKeepsItAll(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        long id = await SentAsync(f, sword, 100L).ConfigureAwait(true);

        foreach ((string table, string operation) in new[] { ("mail_operations", "INSERT"), ("mails", "UPDATE"), ("characters", "UPDATE") })
        {
            await f.BreakAsync(table, operation).ConfigureAwait(true);

            (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(MailResultCode.StorageFailed, table);

            await f.RepairAsync(table).ConfigureAwait(true);
            f.Bag(Bob).Should().BeEmpty(table);
            f.Gold(Bob).Should().Be(0L, table);
            MailRecord letter = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single();
            letter.Items.Should().Equal([sword], table);
            letter.Gold.Should().Be(100L, table);
        }

        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(Ok);
        f.Bag(Bob).Values.Should().Equal(sword);
        f.Gold(Bob).Should().Be(100L);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task SendAndClaim_WhoseAnswerIsLost_HappenExactlyOnce(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        Guid ann = (await f.JoinAsync(Ann, "Ann", Start, (0, sword)).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinAsync(Bob, "Bob").ConfigureAwait(true)).Id;
        f.Store.LoseTheAnswer = true;

        (await f.SendAsync(Ann, "Bob", 100L, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
        long id = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Should().ContainSingle().Subject.MailId;
        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(Ok);
        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(MailResultCode.MailGone);

        (await f.SavedAsync(ann).ConfigureAwait(true)).Gold.Should().Be(Start - 100L - 52L);
        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().BeEmpty();
        (await f.SavedAsync(bob).ConfigureAwait(true)).Gold.Should().Be(100L);
        (await f.SavedAsync(bob).ConfigureAwait(true)).Bag.Values.Should().Equal(sword);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task TwoClaimsAtOnce_GiveTheGoodsOnce(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        long id = await SentAsync(f, sword, 100L).ConfigureAwait(true);
        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();

        Task first = f.Mail.CommandAsync(Bob, MailRequestKind.Claim, id).AsTask();
        await f.UntilAsync(entered).ConfigureAwait(true);
        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().NotBe(Ok);
        release.SetResult();
        await f.PumpAsync(first).ConfigureAwait(true);

        f.Sink.Last(Bob).Result.Should().Be(Ok);
        f.Bag(Bob).Values.Should().Equal(sword);
        f.Gold(Bob).Should().Be(100L);
    }

    [Fact]
    public async Task StepPreparedOutsideTheStarterWorld_IsFinishedThere_AfterThePlayerLeft()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        CharacterRecord ann = await f.CreateCharacterAsync("Ann", Start).ConfigureAwait(true) with { WorldId = "overworld" };
        f.Enter(Ann, ann);
        MailTicket ticket = new() { ConnectionId = Ann, Kind = MailRequestKind.Send, Gold = 100L };
        await f.PumpAsync(f.World.MailSteps.PrepareAsync(ticket).AsTask()).ConfigureAwait(true);
        ticket.Result.Should().Be(Ok);
        f.World.LeaveWorld(Ann).Should().BeTrue();

        await f.PumpAsync(f.World.MailSteps.CompleteAsync(ticket, committed: false).AsTask()).ConfigureAwait(true);
        f.Step(8);
        await f.PumpAsync(f.World.FlushDirtyPersistenceAsync()).ConfigureAwait(true);

        (await f.SavedAsync(ann.Id).ConfigureAwait(true)).Gold.Should().Be(Start);
        // Whatever the leaver is still owed in memory is what they come back with.
        f.World.TryEnterWorld(Ann, ann).Status.Should().Be(OpStatus.Ok);
        f.Step(4);
        f.World.ResolveForConnection(Ann).Wallets.TryGetWalletBalances(Ann, out long gold, out _).Should().BeTrue();
        gold.Should().Be(Start);
    }

    [Theory]
    [InlineData(MailRequestKind.Send)]
    [InlineData(MailRequestKind.Claim)]
    public async Task LeavingWhileTheCommitRuns_NeitherLosesNorCopies(MailRequestKind step)
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        Guid ann = (await f.JoinAsync(Ann, "Ann", Start, (0, sword)).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinAsync(Bob, "Bob").ConfigureAwait(true)).Id;
        long id = 0L;
        if (step == MailRequestKind.Claim)
        {
            (await f.SendAsync(Ann, "Bob", 100L, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
            id = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().MailId;
        }

        (Task entered, TaskCompletionSource release) = f.Store.HoldNextCommit();
        ulong actor = step == MailRequestKind.Send ? Ann : Bob;
        Task pending = step == MailRequestKind.Send
            ? f.Mail.SendAsync(Ann, "Bob", string.Empty, 100L, [new MailLine(0, (ushort)sword.ItemId, 1)]).AsTask()
            : f.Mail.CommandAsync(Bob, step, id).AsTask();
        await f.UntilAsync(entered).ConfigureAwait(true);
        f.World.LeaveWorld(actor);
        release.SetResult();
        await f.PumpAsync(pending).ConfigureAwait(true);
        f.Step(8);
        await f.PumpAsync(f.World.FlushDirtyPersistenceAsync()).ConfigureAwait(true);

        bool claimed = step == MailRequestKind.Claim;
        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().BeEmpty();
        (await f.SavedAsync(ann).ConfigureAwait(true)).Gold.Should().Be(Start - 100L - 52L);
        (await f.SavedAsync(bob).ConfigureAwait(true)).Bag.Values.Should().Equal(claimed ? [sword] : []);
        (await f.SavedAsync(bob).ConfigureAwait(true)).Gold.Should().Be(claimed ? 100L : 0L);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails WHERE has_contents = 1").ConfigureAwait(true)).Should().Be(claimed ? 0L : 1L);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task TwoStoreClaimsOfOneLetter_OnlyOneChangesIt(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        long id = await SentAsync(f, Fancy(f), 100L).ConfigureAwait(true);
        CharacterRecord bob = f.Created("Bob");
        MailRecord letter = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single();
        long now = f.Time.Now.ToUnixTimeMilliseconds();

        MailResultCode[] results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            f.Stores.Mail.CommitAsync(new MailCommit(Guid.NewGuid(), MailRequestKind.Claim, bob, letter, bob.Id, 20, 50, now))))).ConfigureAwait(true);

        letter.MailId.Should().Be(id);
        results.Count(r => r == Ok).Should().Be(1);
        results.Count(r => r == MailResultCode.MailGone).Should().Be(3);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task Claim_WithAFullBag_TakesNothing(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        await f.JoinAsync(Ann, "Ann", Start, (0, sword)).ConfigureAwait(true);
        (int, ItemSlot)[] full = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Select(i => (i, sword with { InstanceId = (ulong)(9000 + i) }))];
        await f.JoinAsync(Bob, "Bob", 0L, full).ConfigureAwait(true);
        (await f.SendAsync(Ann, "Bob", 100L, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
        long id = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().MailId;
        Dictionary<int, ItemSlot> before = f.Bag(Bob);

        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(MailResultCode.BagFull);

        f.Bag(Bob).Should().Equal(before);
        f.Gold(Bob).Should().Be(0L);
        (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().HasContents.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task SendsAtOnce_StopAtTheDaysLimit_AndTheNextDayStartsAgain(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        CharacterRecord ann = await f.CreateCharacterAsync("Ann", Start).ConfigureAwait(true);
        CharacterRecord bob = await f.CreateCharacterAsync("Bob", 0L).ConfigureAwait(true);
        long now = f.Time.Now.ToUnixTimeMilliseconds();

        MailResultCode[] results = await CommitAtOnceAsync(f, ann, bob, 8, sendsPerDay: 3, inbox: 50, now).ConfigureAwait(true);

        results.Count(r => r == Ok).Should().Be(3);
        results.Count(r => r == MailResultCode.DailyLimit).Should().Be(5);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails").ConfigureAwait(true)).Should().Be(3L);
        (await CommitAtOnceAsync(f, ann, bob, 1, 3, 50, now + Day).ConfigureAwait(true)).Should().Equal(Ok);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task SendsAtOnce_StopAtTheInboxSize(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        CharacterRecord ann = await f.CreateCharacterAsync("Ann", Start).ConfigureAwait(true);
        CharacterRecord bob = await f.CreateCharacterAsync("Bob", 0L).ConfigureAwait(true);

        MailResultCode[] results = await CommitAtOnceAsync(f, ann, bob, 8, sendsPerDay: 20, inbox: 3, f.Time.Now.ToUnixTimeMilliseconds())
            .ConfigureAwait(true);

        results.Count(r => r == Ok).Should().Be(3);
        results.Count(r => r == MailResultCode.InboxFull).Should().Be(5);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails").ConfigureAwait(true)).Should().Be(3L);
    }

    [Fact]
    public async Task Send_ToABlockerAnUnknownNameOrOneself_OrWithWordsWhileMuted_IsRefused()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        Guid ann = (await f.JoinAsync(Ann, "Ann", Start, (0, sword)).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinAsync(Bob, "Bob").ConfigureAwait(true)).Id;
        await f.Stores.ChatModeration.SaveAsync(new ChatModerationRecord(bob, ["ann"], default, 0)).ConfigureAwait(true);

        (await f.SendAsync(Ann, "Bob", 1L, string.Empty, 0).ConfigureAwait(true)).Should().Be(MailResultCode.InboxFull);
        (await f.SendAsync(Ann, "Nobody", 1L, string.Empty, 0).ConfigureAwait(true)).Should().Be(MailResultCode.UnknownRecipient);
        (await f.SendAsync(Ann, "ann", 1L, string.Empty, 0).ConfigureAwait(true)).Should().Be(MailResultCode.OwnName);

        await f.Stores.ChatModeration.SaveAsync(new ChatModerationRecord(bob, [], default, 0)).ConfigureAwait(true);
        await f.Stores.ChatModeration.SaveAsync(new ChatModerationRecord(ann, [], f.Time.Now.AddHours(1), 1)).ConfigureAwait(true);
        (await f.SendAsync(Ann, "Bob", 1L, "hello", 0).ConfigureAwait(true)).Should().Be(MailResultCode.Muted);
        (await f.SendAsync(Ann, "Bob", Start, string.Empty, 0).ConfigureAwait(true)).Should().Be(MailResultCode.NotEnoughGold);

        f.Bag(Ann).Values.Should().Equal(sword);
        f.Gold(Ann).Should().Be(Start);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails").ConfigureAwait(true)).Should().Be(0L);

        // A mute stops words, not parcels.
        (await f.SendAsync(Ann, "Bob", 1L, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
    }

    [Fact]
    public async Task Send_ToABlocker_AnswersByteForByteAsToAFullMailbox()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        await f.JoinAsync(Ann, "Ann", Start).ConfigureAwait(true);
        Guid bob = (await f.JoinAsync(Bob, "Bob").ConfigureAwait(true)).Id;
        CharacterRecord full = await f.CreateCharacterAsync("Cid", 0L).ConfigureAwait(true);
        CharacterRecord filler = await f.CreateCharacterAsync("Dee", Start).ConfigureAwait(true);
        long now = f.Time.Now.ToUnixTimeMilliseconds();
        int inbox = f.Economy.Config.Mail.InboxSize;
        for (int i = 0; i < inbox; i++)
        {
            (await f.Stores.Mail.CommitAsync(new MailCommit(
                Guid.NewGuid(),
                MailRequestKind.Send,
                filler,
                new MailRecord(1L + i, filler.Id, filler.Name, full.Id, full.Name, string.Empty, 1L, [], now + (30 * Day)),
                filler.Id,
                1_000,
                inbox,
                now)).ConfigureAwait(true)).Should().Be(Ok);
        }

        await f.Stores.ChatModeration.SaveAsync(new ChatModerationRecord(bob, ["ann"], default, 0)).ConfigureAwait(true);

        // A send the wallet cannot pay is refused for the gold either way, before the mailbox is looked at.
        foreach (long gold in new[] { 1L, Start })
        {
            await f.SendAsync(Ann, "Cid", gold).ConfigureAwait(true);
            byte[] toFull = Packet(f.Sink.Last(Ann));
            await f.SendAsync(Ann, "Bob", gold).ConfigureAwait(true);

            Packet(f.Sink.Last(Ann)).Should().Equal(toFull);
            f.Sink.Last(Ann).Result.Should().Be(gold == Start ? MailResultCode.NotEnoughGold : MailResultCode.InboxFull);
        }

        f.Gold(Ann).Should().Be(Start);
        (await f.InboxAsync(Bob).ConfigureAwait(true)).Total.Should().Be(0);
    }

    [Fact]
    public async Task Send_AwayFromAMailbox_IsRefused_ButTheUnreadCountStillAnswers()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        f.Enter(Ann, await f.CreateCharacterAsync("Ann", Start, tilesAway: 30).ConfigureAwait(true));
        await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);

        (await f.SendAsync(Ann, "Bob", 1L).ConfigureAwait(true)).Should().Be(MailResultCode.OutOfReach);
        await f.PumpAsync(f.Mail.QueryAsync(Ann, open: false, 0).AsTask()).ConfigureAwait(true);

        f.Sink.Last(Ann).Result.Should().Be(Ok);
        f.Gold(Ann).Should().Be(Start);
    }

    [Fact]
    public async Task Delete_IsRefusedUntilTheLetterIsEmptied()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        long id = await SentAsync(f, Fancy(f), 100L).ConfigureAwait(true);

        (await f.RunAsync(Bob, MailRequestKind.Delete, id).ConfigureAwait(true)).Should().Be(MailResultCode.HasContents);
        (await f.RunAsync(Ann, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(MailResultCode.MailGone, "it is not Ann's");
        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(Ok);
        (await f.RunAsync(Bob, MailRequestKind.Delete, id).ConfigureAwait(true)).Should().Be(Ok);

        (await f.InboxAsync(Bob).ConfigureAwait(true)).Total.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task UnclaimedLetter_ReturnsOnce_EvenIfTheServerWasDown_ThenIsLostAfterAnotherMonth(DatabaseProvider provider)
    {
        using MailFixture first = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(first);
        await SentAsync(first, sword, 100L).ConfigureAwait(true);
        CharacterRecord ann = first.Created("Ann");

        // Nothing runs while the month ends.
        first.Time.Now = first.Time.Now.AddDays(31);
        using MailFixture f = await MailFixture.CreateAsync(provider, first).ConfigureAwait(true);
        f.Enter(Ann, (await f.Stores.Characters.FindByIdAsync(ann.Id).ConfigureAwait(true))!);

        MailRecord back = (await f.InboxAsync(Ann).ConfigureAwait(true)).Mails.Should().ContainSingle().Subject;
        back.IsReturned.Should().BeTrue();
        back.SenderName.Should().Be("Bob");
        back.Items.Should().Equal(sword);
        back.Gold.Should().Be(100L);
        (await f.InboxAsync(Ann).ConfigureAwait(true)).Mails.Should().ContainSingle().Which.ExpiresAtUnixMs.Should().Be(back.ExpiresAtUnixMs);

        f.Time.Now = f.Time.Now.AddDays(31);
        (await f.InboxAsync(Ann).ConfigureAwait(true)).Total.Should().Be(0);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails").ConfigureAwait(true)).Should().Be(0L);
    }

    [Theory]
    [MemberData(nameof(MailFixture.Providers), MemberType = typeof(MailFixture))]
    public async Task Return_WhenItFails_KeepsTheLetter_AndSucceedsLaterOnce(DatabaseProvider provider)
    {
        using MailFixture f = await MailFixture.CreateAsync(provider).ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        await SentAsync(f, sword, 100L).ConfigureAwait(true);
        f.Time.Now = f.Time.Now.AddDays(31);
        await f.BreakAsync("mails", "UPDATE").ConfigureAwait(true);

        await f.PumpAsync(f.Mail.QueryAsync(Ann, open: true, 0).AsTask()).ConfigureAwait(true);
        f.Sink.Last(Ann).Result.Should().Be(MailResultCode.StorageFailed);
        (await f.ScalarAsync("SELECT COUNT(*) FROM mails WHERE returned = 0 AND gold = 100").ConfigureAwait(true)).Should().Be(1L);

        await f.RepairAsync("mails").ConfigureAwait(true);
        (await f.InboxAsync(Ann).ConfigureAwait(true)).Mails.Should().ContainSingle().Which.Items.Should().Equal(sword);
        (await f.InboxAsync(Bob).ConfigureAwait(true)).Total.Should().Be(0);
    }

    [Fact]
    public async Task LetterToADeletedCharacter_ComesBackToTheSender()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        ItemSlot sword = Fancy(f);
        await SentAsync(f, sword, 100L).ConfigureAwait(true);
        await f.SqlAsync("DELETE FROM characters WHERE name = 'Bob'").ConfigureAwait(true);

        f.Time.Now = f.Time.Now.AddDays(31);

        (await f.InboxAsync(Ann).ConfigureAwait(true)).Mails.Should().ContainSingle().Which.Items.Should().Equal(sword);
    }

    [Fact]
    public async Task ParcelWithoutContents_IsDeletedAfterAMonth()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        await f.JoinAsync(Ann, "Ann", Start).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        (await f.SendAsync(Ann, "Bob", 0L, "hi").ConfigureAwait(true)).Should().Be(Ok);

        f.Time.Now = f.Time.Now.AddDays(31);

        (await f.InboxAsync(Bob).ConfigureAwait(true)).Total.Should().Be(0);
        (await f.InboxAsync(Ann).ConfigureAwait(true)).Total.Should().Be(0);
    }

    [Fact]
    public async Task Postage_AndTheAttachedGold_AreInTheLedger()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        await f.JoinAsync(Ann, "Ann", Start, (0, Fancy(f))).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        CurrencyLedgerBuffer sent = Watch(f, Ann);
        CurrencyLedgerBuffer claimed = Watch(f, Bob);

        (await f.SendAsync(Ann, "Bob", 100L, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
        long id = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().MailId;
        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(Ok);

        List<CurrencyLedgerEntry> out_ = Drain(sent);
        out_.Select(e => (e.Delta, e.Reason)).Should().Equal((-52L, CurrencyReason.MailPostage), (-100L, CurrencyReason.Mail));
        out_[1].CounterpartyId.Should().Be(Party(f.Created("Bob").Id));
        CurrencyLedgerEntry got = Drain(claimed).Should().ContainSingle().Subject;
        (got.Delta, got.Reason, got.CounterpartyId).Should().Be((100L, CurrencyReason.Mail, Party(f.Created("Ann").Id)));
    }

    [Fact]
    public async Task NoLogLine_CarriesAMessageOrAName()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        await f.JoinAsync(Ann, "Zebulon", Start).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Quintilla").ConfigureAwait(true);
        (await f.SendAsync(Ann, "Quintilla", 100L, "the secret password").ConfigureAwait(true)).Should().Be(Ok);
        long id = (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().MailId;
        (await f.RunAsync(Bob, MailRequestKind.Claim, id).ConfigureAwait(true)).Should().Be(Ok);
        await f.BreakAsync("mails", "INSERT").ConfigureAwait(true);
        (await f.SendAsync(Ann, "Quintilla", 1L, "the secret password").ConfigureAwait(true)).Should().Be(MailResultCode.StorageFailed);

        // The joins are the world's own lines; the mail lines name ids and amounts only.
        string mail = string.Join('\n', f.Log.All.Split('\n').Where(l => l.Contains("ail", StringComparison.Ordinal)));
        mail.Should().Contain("Mail sent").And.Contain("Mail claimed").And.Contain("failed");
        f.Log.All.Should().NotContain("secret password");
        mail.Should().NotContain("Zebulon").And.NotContain("Quintilla");
    }

    // The server keeps no ledger of its own yet, so the test gives a player's wallet one to see what it records.
    private static CurrencyLedgerBuffer Watch(MailFixture f, ulong connection)
    {
        f.World.DefaultWorld.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        CurrencyLedgerBuffer ledger = new();
        typeof(Wallet).GetField("_ledger", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(state!.Wallet, ledger);
        return ledger;
    }

    private static List<CurrencyLedgerEntry> Drain(CurrencyLedgerBuffer ledger)
    {
        List<CurrencyLedgerEntry> entries = [];
        while (ledger.TryDrain(out CurrencyLedgerEntry entry))
        {
            entries.Add(entry);
        }

        return entries;
    }

    private static byte[] Packet((ulong Connection, MailRequestKind Request, MailResultCode Result, long Id, int Unread) answer)
    {
        using MailNotice notice = new() { Request = answer.Request, Result = answer.Result, Id = (ulong)answer.Id, Unread = (ushort)answer.Unread };
        return notice.Serialize();
    }

    private static ulong Party(Guid characterId) => BinaryPrimitives.ReadUInt64LittleEndian(characterId.ToByteArray());

    private static ItemSlot Fancy(MailFixture f) => new(f.Sword, 1, 4242UL, 7.5f, 3, 0f, new ItemEnchantments(0x0102030405UL, 2), new ItemSockets(0x0401));

    private static async Task<long> SentAsync(MailFixture f, ItemSlot item, long gold)
    {
        await f.JoinAsync(Ann, "Ann", Start, (0, item)).ConfigureAwait(true);
        await f.JoinAsync(Bob, "Bob").ConfigureAwait(true);
        (await f.SendAsync(Ann, "Bob", gold, string.Empty, 0).ConfigureAwait(true)).Should().Be(Ok);
        return (await f.InboxAsync(Bob).ConfigureAwait(true)).Mails.Single().MailId;
    }

    private static Task<MailResultCode[]> CommitAtOnceAsync(
        MailFixture f, CharacterRecord from, CharacterRecord to, int count, int sendsPerDay, int inbox, long now) =>
        Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() => f.Stores.Mail.CommitAsync(new MailCommit(
            Guid.NewGuid(),
            MailRequestKind.Send,
            from,
            new MailRecord((now / 1000) + i, from.Id, from.Name, to.Id, to.Name, string.Empty, 1L, [], now + (30 * Day)),
            from.Id,
            sendsPerDay,
            inbox,
            now)))));
}
