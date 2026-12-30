// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Parties;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Chat;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Testing;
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
        using Harness h = Harness.Create();

        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "  hello\u0007 world ").ConfigureAwait(true);

        SentLine line = h.Sink.Lines.Should().ContainSingle().Subject;
        line.Channel.Should().Be(ChatChannel.World);
        line.SenderName.Should().Be("Ann");
        line.SenderId.Should().Be(101UL);
        line.Text.Should().Be("hello world");
        line.Recipients.Should().BeEquivalentTo([Ann, Bob, Cid]);
    }

    [Fact]
    public async Task SubmitAsync_WhisperToOnlinePlayer_ReachesOnlyThem_AndEchoesToTheSender()
    {
        using Harness h = Harness.Create();

        await h.Router.SubmitAsync(Ann, ChatChannel.Whisper, "bob", "psst").ConfigureAwait(true);

        h.Sink.Lines.Should().HaveCount(2);
        h.Sink.Lines[0].Should().BeEquivalentTo(new SentLine([Bob], ChatChannel.Whisper, 101UL, "Ann", "psst", IsOutgoing: false));
        h.Sink.Lines[1].Should().BeEquivalentTo(new SentLine([Ann], ChatChannel.Whisper, 102UL, "Bob", "psst", IsOutgoing: true));
    }

    [Fact]
    public async Task SubmitAsync_WhisperToOfflinePlayer_AnswersPlayerNotFound_AndSendsNothing()
    {
        using Harness h = Harness.Create();
        h.Chat.Presence.OnPlayerLeft(Bob);

        await h.Router.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "are you there?").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        SentNotice notice = h.Sink.Notices.Should().ContainSingle().Subject;
        notice.Recipients.Should().Equal(Ann);
        notice.Kind.Should().Be(SystemNoticeKind.PlayerNotFound);
        notice.Args.Should().Equal("Bob");
    }

    [Fact]
    public async Task SubmitAsync_TooLongOrEmptyOrSystemChannel_IsRejected()
    {
        using Harness h = Harness.Create();

        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, new string('x', ChatLimits.MaxTextLength + 1)).ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.Nearby, null, "\r\n\t").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.System, null, "fake notice").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        h.Sink.Notices.Select(static n => n.Kind).Should().Equal(SystemNoticeKind.MessageRejected, SystemNoticeKind.MessageRejected, SystemNoticeKind.MessageRejected);
    }

    [Fact]
    public async Task SubmitAsync_Guild_WithoutAGuildChannel_IsUnavailable()
    {
        using Harness h = Harness.Create();

        await h.Router.SubmitAsync(Ann, ChatChannel.Guild, null, "hi guild").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        h.Sink.Notices.Should().ContainSingle().Which.Kind.Should().Be(SystemNoticeKind.GuildUnavailable);
    }

    [Fact]
    public async Task SubmitAsync_OverTheWorldLimit_IsRateLimited_ThenMuted_AndTheMuteIsSaved()
    {
        using Harness h = Harness.Create();

        for (int i = 0; i < 4; i++)
        {
            await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "spam " + i).ConfigureAwait(true);
        }

        h.Sink.Lines.Should().ContainSingle();
        h.Sink.Notices.Select(static n => n.Kind).Should().Equal(SystemNoticeKind.RateLimited, SystemNoticeKind.RateLimited, SystemNoticeKind.Muted);
        h.Sink.Notices[2].Args.Should().Equal("30");
        ChatModerationRecord? saved = await h.Store.LoadAsync(s_annId).ConfigureAwait(true);
        saved.Should().NotBeNull();
        saved!.MuteLevel.Should().Be(1);
        saved.MutedUntilUtc.Should().Be(h.Time.Now.AddSeconds(30));

        // A muted player cannot use any channel.
        await h.Router.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "let me talk").ConfigureAwait(true);
        h.Sink.Lines.Should().ContainSingle();
        h.Sink.Notices[^1].Kind.Should().Be(SystemNoticeKind.Muted);
    }

    [Fact]
    public async Task SubmitAsync_ListedWords_AreMasked()
    {
        using Harness h = Harness.Create(new ChatRules { MaskedWords = ["darn", "đéo"] });

        await h.Router.SubmitAsync(Ann, ChatChannel.Nearby, null, "Darn it, đéo biết, darned").ConfigureAwait(true);

        h.Sink.Lines.Should().ContainSingle().Which.Text.Should().Be("**** it, *** biết, darned");
    }

    [Fact]
    public async Task SetBlockedAsync_BlockedSender_NeverReachesTheBlocker_OnWorldNearbyOrWhisper()
    {
        using Harness h = Harness.Create();
        h.Nearby.Result = [Ann, Bob, Cid];
        await h.Chat.BlockLists.SetBlockedAsync(Bob, "ann", block: true).ConfigureAwait(true);
        h.Sink.Notices.Should().ContainSingle().Which.Should().BeEquivalentTo(new SentNotice([Bob], SystemNoticeKind.Blocked, ["Ann"], 0U));

        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "hello all").ConfigureAwait(true);
        h.Time.Advance(TimeSpan.FromSeconds(10));
        await h.Router.SubmitAsync(Ann, ChatChannel.Nearby, null, "hello near").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "hello bob").ConfigureAwait(true);

        h.Sink.Lines[0].Recipients.Should().BeEquivalentTo([Ann, Cid]);
        h.Sink.Lines[1].Recipients.Should().BeEquivalentTo([Ann, Cid]);
        h.Sink.Lines.Skip(2).Should().ContainSingle("only the sender's own copy of the whisper goes out")
            .Which.Recipients.Should().Equal(Ann);

        // Bob's own lines still reach Ann: a block is one-way.
        await h.Router.SubmitAsync(Bob, ChatChannel.Whisper, "Ann", "hi").ConfigureAwait(true);
        h.Sink.Lines[^2].Recipients.Should().Equal(Ann);
    }

    [Fact]
    public async Task SetBlockedAsync_IsSaved_AndRestoredOnTheNextLogin_ThenUnblockLiftsIt()
    {
        using Harness h = Harness.Create();
        await h.Chat.BlockLists.SetBlockedAsync(Bob, "Ann", block: true).ConfigureAwait(true);
        (await h.Store.LoadAsync(s_bobId).ConfigureAwait(true))!.BlockedNames.Should().Equal("Ann");

        // Bob logs out and back in on a new connection: the block comes back from the store.
        h.Chat.Presence.OnPlayerLeft(Bob);
        h.Chat.Presence.OnPlayerEntered(20UL, s_bobId, "Bob", 202UL);
        await Eventually.UntilAsync(() => h.Chat.Roster.Count == 3, "all three are online").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "after relog").ConfigureAwait(true);
        h.Sink.Lines[^1].Recipients.Should().NotContain(20UL);

        await h.Chat.BlockLists.SetBlockedAsync(20UL, "Ann", block: false).ConfigureAwait(true);
        (await h.Store.LoadAsync(s_bobId).ConfigureAwait(true))!.BlockedNames.Should().BeEmpty();
        h.Time.Advance(TimeSpan.FromSeconds(10));
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "unblocked").ConfigureAwait(true);
        h.Sink.Lines[^1].Recipients.Should().Contain(20UL);
    }

    [Fact]
    public async Task SetBlockedAsync_UnknownName_AnswersPlayerNotFound()
    {
        using Harness h = Harness.Create();

        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Nobody", block: true).ConfigureAwait(true);

        h.Sink.Notices.Should().ContainSingle().Which.Kind.Should().Be(SystemNoticeKind.PlayerNotFound);
        (await h.Store.LoadAsync(s_annId).ConfigureAwait(true)).Should().BeNull();
    }

    [Fact]
    public async Task SubmitAsync_Nearby_SendsToThePlayersTheWorldFound()
    {
        using Harness h = Harness.Create();
        h.Nearby.Result = [Ann, Cid];

        await h.Router.SubmitAsync(Ann, ChatChannel.Nearby, null, "anyone here?").ConfigureAwait(true);

        h.Nearby.LastRadius.Should().Be(new ChatRules().NearbyRadius);
        h.Sink.Lines.Should().ContainSingle().Which.Recipients.Should().BeEquivalentTo([Ann, Cid]);
    }

    [Fact]
    public void Offer_AcceptedOnce_CallsTheFeature_AndASecondAnswerIsExpired()
    {
        using Harness h = Harness.Create();
        List<bool> answers = [];

        uint id = h.Chat.Notices.Offer(Bob, SystemNoticeKind.TradeInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann");
        h.Chat.Answers.Answer(Bob, id, accept: true);
        h.Chat.Answers.Answer(Bob, id, accept: false);

        id.Should().NotBe(0U);
        answers.Should().Equal(true);
        h.Sink.Notices[0].Should().BeEquivalentTo(new SentNotice([Bob], SystemNoticeKind.TradeInvite, ["Ann"], id));
        h.Sink.Notices[1].Kind.Should().Be(SystemNoticeKind.OfferExpired);
    }

    [Fact]
    public void Offer_AnsweredByAnotherPlayer_OrAfterItsLifetime_IsIgnored()
    {
        using Harness h = Harness.Create();
        List<bool> answers = [];
        uint id = h.Chat.Notices.Offer(Bob, SystemNoticeKind.FriendInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann");

        h.Chat.Answers.Answer(Cid, id, accept: true);
        h.Time.Advance(TimeSpan.FromSeconds(31));
        h.Chat.Answers.Answer(Bob, id, accept: true);

        answers.Should().BeEmpty();
        h.Chat.Notices.Offer(99UL, SystemNoticeKind.TradeInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann").Should().Be(0U, "the player is not online");
    }

    [Fact]
    public void Offer_AnsweredAfterItsLifetime_AnswersOfferExpired()
    {
        using Harness h = Harness.Create();
        List<bool> answers = [];
        uint id = h.Chat.Notices.Offer(Bob, SystemNoticeKind.FriendInvite, TimeSpan.FromSeconds(30), answers.Add, "Ann");

        h.Time.Advance(TimeSpan.FromSeconds(31));
        h.Chat.Answers.Answer(Bob, id, accept: true);

        answers.Should().BeEmpty();
        h.Sink.Notices.Select(static n => n.Kind).Should().Equal(SystemNoticeKind.FriendInvite, SystemNoticeKind.OfferExpired);
    }

    [Theory]
    [InlineData(ChatChannel.World)]
    [InlineData(ChatChannel.Nearby)]
    [InlineData(ChatChannel.Whisper)]
    [InlineData(ChatChannel.Guild)]
    [InlineData(ChatChannel.Party)]
    public async Task SubmitAsync_WhileMuted_IsRefusedOnEveryChannel(ChatChannel channel)
    {
        using Harness h = Harness.Create();
        h.Router = h.Chat.Router(h.Nearby, new EveryGroup(), new EveryGroup());
        h.Nearby.Result = [Bob];
        (await h.Chat.Moderator.MutePlayerAsync("Ann", TimeSpan.FromMinutes(1)).ConfigureAwait(true)).Should().BeTrue();

        await h.Router.SubmitAsync(Ann, channel, "Bob", "hello").ConfigureAwait(true);

        h.Sink.Lines.Should().BeEmpty();
        SentNotice notice = h.Sink.Notices.Should().ContainSingle().Subject;
        notice.Kind.Should().Be(SystemNoticeKind.Muted);
        notice.Args.Should().Equal("60");
    }

    private sealed class EveryGroup : IGuildChannel, IPartyChannel
    {
        public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output) => Add(output);

        public bool TryCollectPartyRecipients(ulong connectionId, List<ulong> output) => Add(output);

        private static bool Add(List<ulong> output)
        {
            output.Add(Bob);
            return true;
        }
    }

    [Fact]
    public void Announce_ReachesEveryone_AsAnAnnouncementNotice()
    {
        using Harness h = Harness.Create();

        h.Chat.Notices.Announce("Server restarts in 5 minutes");

        SentNotice notice = h.Sink.Notices.Should().ContainSingle().Subject;
        notice.Kind.Should().Be(SystemNoticeKind.Announcement);
        notice.Args.Should().Equal("Server restarts in 5 minutes");
        notice.Recipients.Should().BeEquivalentTo([Ann, Bob, Cid]);
    }

    [Fact]
    public async Task SubmitAsync_World_WithEnoughDiamonds_ChargesTheFeeExactlyOnce_AndSends()
    {
        using Harness h = Harness.WithFees(worldFee: 2, annDiamonds: 5);

        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "paid shout").ConfigureAwait(true);

        h.Wallet.Charges.Should().Equal((Ann, 2L));
        h.Wallet[Ann].Should().Be(3);
        h.Sink.Lines.Should().ContainSingle().Which.Channel.Should().Be(ChatChannel.World);
        h.Sink.Notices.Should().BeEmpty();
    }

    [Fact]
    public async Task SubmitAsync_World_WithTooFewDiamonds_SendsNothing_ChargesNothing_AndIsNotAViolation()
    {
        using Harness h = Harness.WithFees(worldFee: 2, annDiamonds: 1);

        for (int i = 0; i < 4; i++)
        {
            h.Time.Advance(TimeSpan.FromSeconds(6));
            await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "can't pay").ConfigureAwait(true);
        }

        h.Sink.Lines.Should().BeEmpty();
        h.Wallet.Charges.Should().BeEmpty();
        h.Wallet[Ann].Should().Be(1);
        h.Sink.Notices.Should().HaveCount(4).And.OnlyContain(n => n.Kind == SystemNoticeKind.InsufficientDiamonds && n.Args.SequenceEqual(new[] { "2" }));
        (await h.Store.LoadAsync(s_annId).ConfigureAwait(true)).Should().BeNull("an unpaid line never counts towards a mute");
    }

    [Fact]
    public async Task SubmitAsync_World_RefusedByValidationRateLimitOrMute_ChargesNothing()
    {
        using Harness h = Harness.WithFees(worldFee: 1, annDiamonds: 100);

        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "\r\n").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, new string('x', ChatLimits.MaxTextLength + 1)).ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "first").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "too fast").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "too fast").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "muted now").ConfigureAwait(true);
        h.Time.Advance(TimeSpan.FromSeconds(10));
        await h.Router.SubmitAsync(Ann, ChatChannel.World, null, "still muted").ConfigureAwait(true);

        h.Wallet.Charges.Should().Equal((Ann, 1L));
        h.Sink.Lines.Should().ContainSingle().Which.Text.Should().Be("first");
        h.Sink.Notices.Select(static n => n.Kind).Should().Equal(
            SystemNoticeKind.MessageRejected,
            SystemNoticeKind.MessageRejected,
            SystemNoticeKind.RateLimited,
            SystemNoticeKind.RateLimited,
            SystemNoticeKind.Muted,
            SystemNoticeKind.Muted);
    }

    [Fact]
    public async Task SubmitAsync_NearbyAndWhisper_AreFree()
    {
        using Harness h = Harness.WithFees(worldFee: 3, annDiamonds: 0);
        h.Nearby.Result = [Ann, Bob];

        await h.Router.SubmitAsync(Ann, ChatChannel.Nearby, null, "near").ConfigureAwait(true);
        await h.Router.SubmitAsync(Ann, ChatChannel.Whisper, "Bob", "psst").ConfigureAwait(true);

        h.Wallet.Charges.Should().BeEmpty();
        h.Sink.Lines.Should().HaveCount(3);
    }

    [Fact]
    public void OnPlayerEntered_SendsTheWorldFee_OrZeroWithoutACollector()
    {
        using Harness withFees = Harness.WithFees(worldFee: 2, annDiamonds: 0);
        withFees.Sink.Settings.Should().Equal((Ann, 2), (Bob, 2), (Cid, 2));
        using Harness noFees = Harness.Create();
        noFees.Sink.Settings.Should().OnlyContain(s => s.Fee == 0);
    }

    [Fact]
    public async Task BlockedListChangedEvent_IsSyncedOnWorldEntry_AndOnBlockUnblock()
    {
        using Harness h = Harness.Create();
        h.Sink.BlockedLists.Should().Contain(b => b.ConnectionId == Ann && b.Names.Length == 0);

        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Cid", block: true).ConfigureAwait(true);
        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: true).ConfigureAwait(true);
        h.Sink.BlockedLists.Last(b => b.ConnectionId == Ann).Names.Should().Equal("Bob", "Cid");

        await h.Chat.BlockLists.SetBlockedAsync(Ann, "Bob", block: false).ConfigureAwait(true);
        h.Sink.BlockedLists.Last(b => b.ConnectionId == Ann).Names.Should().Equal("Cid");

        // Re-login replays persisted block list cleanly from store.
        h.Chat.Presence.OnPlayerLeft(Ann);
        h.Sink.BlockedLists.Clear();
        h.Chat.Presence.OnPlayerEntered(Ann, s_annId, "Ann", 101UL);
        for (int spin = 0; spin < 50 && h.Sink.BlockedLists.Count == 0; spin++)
        {
            await Task.Delay(10).ConfigureAwait(true);
        }

        h.Sink.BlockedLists.Should().ContainSingle(b => b.ConnectionId == Ann).Which.Names.Should().Equal("Cid");
    }

    private sealed record SentLine(ulong[] Recipients, ChatChannel Channel, ulong SenderId, string SenderName, string Text, bool IsOutgoing);

    private sealed record SentNotice(ulong[] Recipients, SystemNoticeKind Kind, string[] Args, uint NoticeId);

    private sealed class RecordingChatSink : IChatOutboundSink
    {
        public List<SentLine> Lines { get; } = [];

        public List<SentNotice> Notices { get; } = [];

        public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing) =>
            this.Lines.Add(new SentLine(recipientConnectionIds.ToArray(), channel, senderId, senderName, text, isOutgoing));

        public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId) =>
            this.Notices.Add(new SentNotice(recipientConnectionIds.ToArray(), kind, args, noticeId));

        public List<(ulong ConnectionId, ushort Fee)> Settings { get; } = [];

        public List<(ulong ConnectionId, string[] Names)> BlockedLists { get; } = [];

        public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds) => this.Settings.Add((connectionId, worldFeeDiamonds));

        public void SendBlockedListChangedEvent(ulong connectionId, string[] names) => this.BlockedLists.Add((connectionId, names));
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

    private sealed class FakeWallet : IDiamondFeeCollector
    {
        private readonly Dictionary<ulong, long> _diamonds = [];

        public List<(ulong ConnectionId, long Diamonds)> Charges { get; } = [];

        public long this[ulong connectionId]
        {
            get => _diamonds.GetValueOrDefault(connectionId);
            set => _diamonds[connectionId] = value;
        }

        public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds)
        {
            if (this[connectionId] < diamonds)
            {
                return ValueTask.FromResult(false);
            }

            this[connectionId] -= diamonds;
            this.Charges.Add((connectionId, diamonds));
            return ValueTask.FromResult(true);
        }
    }

    private sealed class Harness : IDisposable
    {
        private readonly CarbonDatabase _database = CarbonDatabase.CreateInMemory();

        private Harness(ChatRules rules, bool withFees)
        {
            this.Chat = new ChatParts(rules, this.Sink, this.Store, this.Time, fees: withFees ? this.Wallet : null);
            this.Router = this.Chat.Router(this.Nearby);
            this.Chat.Presence.OnPlayerEntered(Ann, s_annId, "Ann", 101UL);
            this.Chat.Presence.OnPlayerEntered(Bob, s_bobId, "Bob", 102UL);
            this.Chat.Presence.OnPlayerEntered(Cid, s_cidId, "Cid", 103UL);
        }

        public RecordingChatSink Sink { get; } = new();

        public FakeNearby Nearby { get; } = new();

        public ChatModerationStore Store => _database.ChatModeration;

        public void Dispose() => _database.Dispose();

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

        public FakeWallet Wallet { get; } = new();

        public ChatParts Chat { get; }

        public ChatRouter Router { get; set; }

        public static Harness Create(ChatRules? rules = null) => new(rules ?? new ChatRules(), withFees: false);

        public static Harness WithFees(int worldFee, long annDiamonds)
        {
            Harness h = new(new ChatRules { WorldFeeDiamonds = worldFee }, withFees: true);
            h.Wallet[Ann] = annDiamonds;
            return h;
        }
    }
}
