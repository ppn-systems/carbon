// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.InMemory;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Chat routing, refusals, block lists, offers and the saved moderation state (ADR-058).</summary>
public sealed class ChatServiceTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;

    private static readonly Guid s_annId = Guid.NewGuid();
    private static readonly Guid s_bobId = Guid.NewGuid();
    private static readonly Guid s_cidId = Guid.NewGuid();

    [Fact]
    public async Task SubmitAsync_World_ReachesEveryOnlinePlayer_WithTheCleanedLine()
    {
        Harness h = Harness.Create();

        await h.Chat.SubmitAsync(Ann, ChatChannel.World, null, "  hello\u0007 world ").ConfigureAwait(true);

        SentLine line = h.Sink.Lines.Should().ContainSingle().Subject;
        line.Channel.Should().Be(ChatChannel.World);
        line.SenderName.Should().Be("Ann");
        line.SenderId.Should().Be(101UL);
        line.Text.Should().Be("hello world");
        line.ServerTick.Should().Be(42UL);
        line.Recipients.Should().BeEquivalentTo([Ann, Bob, Cid]);
    }

    [Fact]
    public async Task SubmitAsync_WhisperToOnlinePlayer_ReachesOnlyThem_AndEchoesToTheSender()
    {
        Harness h = Harness.Create();

        await h.Chat.SubmitAsync(Ann, ChatChannel.Whisper, "bob", "psst").ConfigureAwait(true);

        h.Sink.Lines.Should().HaveCount(2);
        h.Sink.Lines[0].Should().BeEquivalentTo(new SentLine([Bob], ChatChannel.Whisper, 101UL, "Ann", "psst", 42UL, IsOutgoing: false));
        h.Sink.Lines[1].Should().BeEquivalentTo(new SentLine([Ann], ChatChannel.Whisper, 102UL, "Bob", "psst", 42UL, IsOutgoing: true));
    }

    [Fact]
    public async Task SubmitAsync_WhisperToOfflinePlayer_AnswersPlayerNotFound_AndSendsNothing()
    {
        Harness h = Harness.Create();
        h.Chat.OnPlayerLeft(Bob);

        await h.Chat.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "are you there?").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        SentNotice notice = h.Sink.Notices.Should().ContainSingle().Subject;
        notice.Recipients.Should().Equal(Ann);
        notice.Kind.Should().Be(SystemNoticeKind.PlayerNotFound);
        notice.Args.Should().Equal("Bob");
    }

    [Fact]
    public async Task SubmitAsync_TooLongOrEmptyOrSystemChannel_IsRejected()
    {
        Harness h = Harness.Create();

        await h.Chat.SubmitAsync(Ann, ChatChannel.World, null, new string('x', ChatLimits.MaxTextLength + 1)).ConfigureAwait(true);
        await h.Chat.SubmitAsync(Ann, ChatChannel.Nearby, null, "\r\n\t").ConfigureAwait(true);
        await h.Chat.SubmitAsync(Ann, ChatChannel.System, null, "fake notice").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        h.Sink.Notices.Select(static n => n.Kind).Should().Equal(SystemNoticeKind.MessageRejected, SystemNoticeKind.MessageRejected, SystemNoticeKind.MessageRejected);
    }

    [Fact]
    public async Task SubmitAsync_Guild_IsUnavailableUntilGuildsExist()
    {
        Harness h = Harness.Create();

        await h.Chat.SubmitAsync(Ann, ChatChannel.Guild, null, "hi guild").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        h.Sink.Notices.Should().ContainSingle().Which.Kind.Should().Be(SystemNoticeKind.GuildUnavailable);
    }

    [Fact]
    public async Task SubmitAsync_OverTheWorldLimit_IsRateLimited_ThenMuted_AndTheMuteIsSaved()
    {
        Harness h = Harness.Create();

        for (int i = 0; i < 4; i++)
        {
            await h.Chat.SubmitAsync(Ann, ChatChannel.World, null, "spam " + i).ConfigureAwait(true);
        }

        h.Sink.Lines.Should().ContainSingle();
        h.Sink.Notices.Select(static n => n.Kind).Should().Equal(SystemNoticeKind.RateLimited, SystemNoticeKind.RateLimited, SystemNoticeKind.Muted);
        h.Sink.Notices[2].Args.Should().Equal("30");
        ChatModerationRecord? saved = await h.Store.LoadAsync(s_annId).ConfigureAwait(true);
        saved.Should().NotBeNull();
        saved!.MuteLevel.Should().Be(1);
        saved.MutedUntilUtc.Should().Be(h.Time.Now.AddSeconds(30));

        // A muted player cannot use any channel.
        await h.Chat.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "let me talk").ConfigureAwait(true);
        h.Sink.Lines.Should().ContainSingle();
        h.Sink.Notices[^1].Kind.Should().Be(SystemNoticeKind.Muted);
    }

    [Fact]
    public async Task SubmitAsync_ListedWords_AreMasked()
    {
        Harness h = Harness.Create(new ChatRules { MaskedWords = ["darn", "đéo"] });

        await h.Chat.SubmitAsync(Ann, ChatChannel.Nearby, null, "Darn it, đéo biết, darned").ConfigureAwait(true);

        h.Sink.Lines.Should().ContainSingle().Which.Text.Should().Be("**** it, *** biết, darned");
    }

    [Fact]
    public async Task SetBlockedAsync_BlockedSender_NeverReachesTheBlocker_OnWorldNearbyOrWhisper()
    {
        Harness h = Harness.Create();
        h.Nearby.Result = [Ann, Bob, Cid];
        await h.Chat.SetBlockedAsync(Bob, "ann", block: true).ConfigureAwait(true);
        h.Sink.Notices.Should().ContainSingle().Which.Should().BeEquivalentTo(new SentNotice([Bob], SystemNoticeKind.Blocked, ["Ann"], 0U));

        await h.Chat.SubmitAsync(Ann, ChatChannel.World, null, "hello all").ConfigureAwait(true);
        h.Time.Advance(10);
        await h.Chat.SubmitAsync(Ann, ChatChannel.Nearby, null, "hello near").ConfigureAwait(true);
        await h.Chat.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "hello bob").ConfigureAwait(true);

        h.Sink.Lines[0].Recipients.Should().BeEquivalentTo([Ann, Cid]);
        h.Sink.Lines[1].Recipients.Should().BeEquivalentTo([Ann, Cid]);
        h.Sink.Lines.Skip(2).Should().ContainSingle("only the sender's own copy of the whisper goes out")
            .Which.Recipients.Should().Equal(Ann);

        // Bob's own lines still reach Ann: a block is one-way.
        await h.Chat.SubmitAsync(Bob, ChatChannel.Whisper, "Ann", "hi").ConfigureAwait(true);
        h.Sink.Lines[^2].Recipients.Should().Equal(Ann);
    }

    [Fact]
    public async Task SetBlockedAsync_IsSaved_AndRestoredOnTheNextLogin_ThenUnblockLiftsIt()
    {
        Harness h = Harness.Create();
        await h.Chat.SetBlockedAsync(Bob, "Ann", block: true).ConfigureAwait(true);
        (await h.Store.LoadAsync(s_bobId).ConfigureAwait(true))!.BlockedNames.Should().Equal("Ann");

        // Bob logs out and back in on a new connection: the block comes back from the store.
        h.Chat.OnPlayerLeft(Bob);
        h.Chat.OnPlayerEntered(20UL, s_bobId, "Bob", 202UL);
        await WaitForAsync(() => h.Chat.OnlineCount == 3).ConfigureAwait(true);
        await h.Chat.SubmitAsync(Ann, ChatChannel.World, null, "after relog").ConfigureAwait(true);
        h.Sink.Lines[^1].Recipients.Should().NotContain(20UL);

        await h.Chat.SetBlockedAsync(20UL, "Ann", block: false).ConfigureAwait(true);
        (await h.Store.LoadAsync(s_bobId).ConfigureAwait(true))!.BlockedNames.Should().BeEmpty();
        h.Time.Advance(10);
        await h.Chat.SubmitAsync(Ann, ChatChannel.World, null, "unblocked").ConfigureAwait(true);
        h.Sink.Lines[^1].Recipients.Should().Contain(20UL);
    }

    [Fact]
    public async Task SetBlockedAsync_UnknownName_AnswersPlayerNotFound()
    {
        Harness h = Harness.Create();

        await h.Chat.SetBlockedAsync(Ann, "Nobody", block: true).ConfigureAwait(true);

        h.Sink.Notices.Should().ContainSingle().Which.Kind.Should().Be(SystemNoticeKind.PlayerNotFound);
        (await h.Store.LoadAsync(s_annId).ConfigureAwait(true)).Should().BeNull();
    }

    [Fact]
    public async Task SubmitAsync_Nearby_SendsToThePlayersTheWorldFound()
    {
        Harness h = Harness.Create();
        h.Nearby.Result = [Ann, Cid];

        await h.Chat.SubmitAsync(Ann, ChatChannel.Nearby, null, "anyone here?").ConfigureAwait(true);

        h.Nearby.LastRadius.Should().Be(new ChatRules().NearbyRadius);
        h.Sink.Lines.Should().ContainSingle().Which.Recipients.Should().BeEquivalentTo([Ann, Cid]);
    }

    [Fact]
    public void Offer_AcceptedOnce_CallsTheFeature_AndASecondAnswerIsExpired()
    {
        Harness h = Harness.Create();
        List<bool> answers = [];

        uint id = h.Chat.Offer(Bob, SystemNoticeKind.TradeInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann");
        h.Chat.Answer(Bob, id, accept: true);
        h.Chat.Answer(Bob, id, accept: false);

        id.Should().NotBe(0U);
        answers.Should().Equal(true);
        h.Sink.Notices[0].Should().BeEquivalentTo(new SentNotice([Bob], SystemNoticeKind.TradeInvite, ["Ann"], id));
        h.Sink.Notices[1].Kind.Should().Be(SystemNoticeKind.OfferExpired);
    }

    [Fact]
    public void Offer_AnsweredByAnotherPlayer_OrAfterItsLifetime_IsIgnored()
    {
        Harness h = Harness.Create();
        List<bool> answers = [];
        uint id = h.Chat.Offer(Bob, SystemNoticeKind.FriendInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann");

        h.Chat.Answer(Cid, id, accept: true);
        h.Time.Advance(31);
        h.Chat.Answer(Bob, id, accept: true);

        answers.Should().BeEmpty();
        h.Chat.Offer(99UL, SystemNoticeKind.TradeInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann").Should().Be(0U, "the player is not online");
    }

    [Fact]
    public void Announce_ReachesEveryone_AsAnAnnouncementNotice()
    {
        Harness h = Harness.Create();

        h.Chat.Announce("Server restarts in 5 minutes");

        SentNotice notice = h.Sink.Notices.Should().ContainSingle().Subject;
        notice.Kind.Should().Be(SystemNoticeKind.Announcement);
        notice.Args.Should().Equal("Server restarts in 5 minutes");
        notice.Recipients.Should().BeEquivalentTo([Ann, Bob, Cid]);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(5).ConfigureAwait(true);
        }
    }

    private sealed record SentLine(ulong[] Recipients, ChatChannel Channel, ulong SenderId, string SenderName, string Text, ulong ServerTick, bool IsOutgoing);

    private sealed record SentNotice(ulong[] Recipients, SystemNoticeKind Kind, string[] Args, uint NoticeId);

    private sealed class RecordingChatSink : IChatOutboundSink
    {
        public List<SentLine> Lines { get; } = [];

        public List<SentNotice> Notices { get; } = [];

        public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing) =>
            this.Lines.Add(new SentLine(recipientConnectionIds.ToArray(), channel, senderId, senderName, text, serverTick, isOutgoing));

        public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) =>
            this.Notices.Add(new SentNotice(recipientConnectionIds.ToArray(), kind, args, noticeId));
    }

    private sealed class FakeNearby : INearbyPlayerQuery
    {
        public ulong[] Result { get; set; } = [];

        public float LastRadius { get; private set; }

        public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output)
        {
            this.LastRadius = radius;
            output.AddRange(this.Result);
            return ValueTask.FromResult(true);
        }
    }

    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => this.Now;

        public void Advance(double seconds) => this.Now = this.Now.AddSeconds(seconds);
    }

    private sealed class Harness
    {
        private Harness(ChatRules rules)
        {
            this.Chat = new ChatService(rules, this.Sink, this.Nearby, this.Store, () => 42UL, this.Time);
            this.Chat.OnPlayerEntered(Ann, s_annId, "Ann", 101UL);
            this.Chat.OnPlayerEntered(Bob, s_bobId, "Bob", 102UL);
            this.Chat.OnPlayerEntered(Cid, s_cidId, "Cid", 103UL);
        }

        public RecordingChatSink Sink { get; } = new();

        public FakeNearby Nearby { get; } = new();

        public InMemoryChatModerationStore Store { get; } = new();

        public ManualTime Time { get; } = new();

        public ChatService Chat { get; }

        public static Harness Create(ChatRules? rules = null) => new(rules ?? new ChatRules());
    }
}
