// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World.Core;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Achievements;
using Carbon.Social.Guilds;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Friends, presence, guilds, invites, limits and guild chat (ADR-060).</summary>
public sealed class SocialServiceTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;

    [Fact]
    public async Task FriendRequest_Accepted_AddsBothSides_SavesAndSendsLists()
    {
        using Harness h = Harness.Create();
        AchievementProbe achievements = new();
        h.Social.Achievements = achievements.Ledger;

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "bob").ConfigureAwait(true);
        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.FriendRequestSent);
        h.Answer(Bob, SystemNoticeKind.FriendInvite, accept: true);
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);

        h.SocialSink.LastFriendList(Ann).Should().BeEquivalentTo(new SentFriendList(["Bob"], [true]));
        h.SocialSink.LastFriendList(Bob).Should().BeEquivalentTo(new SentFriendList(["Ann"], [true]));
        h.ExpectNotice(Ann, SystemNoticeKind.FriendAdded, "Bob");
        (await h.Store.Friends.LoadFriendsAsync(h.Id(Ann)).ConfigureAwait(true)).Should().ContainSingle().Which.FriendName.Should().Be("Bob");
        (await h.Store.Friends.LoadFriendsAsync(h.Id(Bob)).ConfigureAwait(true)).Should().ContainSingle().Which.FriendName.Should().Be("Ann");
        (await achievements.CountAsync(h.Id(Ann), AchievementCounter.Friends).ConfigureAwait(true)).Should().Be(1U);
        (await achievements.CountAsync(h.Id(Bob), AchievementCounter.Friends).ConfigureAwait(true)).Should().Be(1U);
    }

    [Fact]
    public async Task FriendRequest_Declined_TellsTheRequester_AndAddsNothing()
    {
        using Harness h = Harness.Create();

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Bob").ConfigureAwait(true);
        h.Answer(Bob, SystemNoticeKind.FriendInvite, accept: false);

        h.ExpectNotice(Ann, SystemNoticeKind.RequestDeclined, "Bob");
        (await h.Store.Friends.LoadFriendsAsync(h.Id(Ann)).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task FriendRequest_ToAPlayerWhoBlockedTheSender_IsNeverDelivered_ButLooksSent()
    {
        using Harness h = Harness.Create();
        await h.Chat.BlockLists.SetBlockedAsync(Bob, "Ann", block: true).ConfigureAwait(true);

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Bob").ConfigureAwait(true);

        h.ChatSink.Notices.Should().NotContain(n => n.Kind == SystemNoticeKind.FriendInvite);
        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.FriendRequestSent);
    }

    [Fact]
    public async Task FriendRequest_IsRateLimited_PerWindow()
    {
        using Harness h = Harness.Create(new SocialRules { MaxRequests = 2, RequestWindowSeconds = 60f });

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Bob").ConfigureAwait(true);
        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Cid").ConfigureAwait(true);
        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Bob").ConfigureAwait(true);
        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.TooManyRequests);

        h.Time.Advance(TimeSpan.FromSeconds(61));
        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Bob").ConfigureAwait(true);
        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.FriendRequestSent);
    }

    [Fact]
    public async Task FriendRequest_WhenAListIsFull_IsRefused()
    {
        Carbon.Application.Social.SocialStores store = TestWorld.EphemeralDatabase.Social;
        Guid annId = Guid.NewGuid();
        for (int i = 0; i < SocialLimits.MaxFriends; i++)
        {
            await store.Friends.AddFriendshipAsync(new FriendRecord(annId, "Ann"), new FriendRecord(Guid.NewGuid(), $"F{i}")).ConfigureAwait(true);
        }

        using Harness h = Harness.Create(store: store, annId: annId);

        await h.Social.Requests.FriendAsync(Bob, FriendVerb.Request, "Ann").ConfigureAwait(true);

        h.ExpectNotice(Bob, SystemNoticeKind.FriendListFull, "Ann");
        h.ChatSink.Notices.Should().NotContain(n => n.Kind == SystemNoticeKind.FriendInvite);
    }

    [Fact]
    public async Task Presence_IsOnlineOrOfflineOnly_AndAZoneChangeSendsNothing()
    {
        using Harness h = Harness.Create();
        await h.MakeFriendsAsync(Ann, Bob).ConfigureAwait(true);
        h.SocialSink.Presence.Clear();

        h.Leave(Bob);
        h.SocialSink.Presence.Should().ContainSingle().Which.Should().BeEquivalentTo(new SentPresence([Ann], "Bob", false));

        h.Enter(Bob);
        h.SocialSink.Presence.Last().Should().BeEquivalentTo(new SentPresence([Ann], "Bob", true));
        h.SocialSink.LastFriendList(Bob).Should().BeEquivalentTo(new SentFriendList(["Ann"], [true]));

        int before = h.SocialSink.Presence.Count;
        h.Social.Presence.OnPlayerEntered(Bob, h.Id(Bob), "Bob", 999UL); // zone transfer: same character, new entity id
        h.SocialSink.Presence.Should().HaveCount(before);
    }

    [Fact]
    public async Task RemoveFriend_RemovesBothSides()
    {
        using Harness h = Harness.Create();
        await h.MakeFriendsAsync(Ann, Bob).ConfigureAwait(true);

        await h.Social.Requests.FriendAsync(Bob, FriendVerb.Remove, "ann").ConfigureAwait(true);

        h.SocialSink.LastFriendList(Ann).Names.Should().BeEmpty();
        h.SocialSink.LastFriendList(Bob).Names.Should().BeEmpty();
        (await h.Store.Friends.LoadFriendsAsync(h.Id(Ann)).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task CreateGuild_ChargesGold_MakesTheFounderLeader_AndBroadcastsTheTag()
    {
        using Harness h = Harness.Create(cost: 500);
        h.Wallet[Ann] = 800;
        AchievementProbe achievements = new();
        h.Social.Achievements = achievements.Ledger;

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Create, null, "  Dragon   Riders ", "dr").ConfigureAwait(true);

        h.Wallet[Ann].Should().Be(300);
        h.ExpectNotice(Ann, SystemNoticeKind.GuildCreated, "Dragon Riders", "DR");
        GuildInfoView info = h.SocialSink.LastGuildInfo(Ann);
        info.Name.Should().Be("Dragon Riders");
        info.MyRank.Should().Be(GuildRank.Leader);
        info.Members.Select(static m => m.Name).Should().Equal("Ann");
        h.SocialSink.Tags.Last().Should().BeEquivalentTo(new SentTags([Ann, Bob, Cid], false, ["Ann"], ["DR"]));
        (await h.Store.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Which.Tag.Should().Be("DR");
        (await achievements.CountAsync(h.Id(Ann), AchievementCounter.GuildJoined).ConfigureAwait(true)).Should().Be(1U);
    }

    [Fact]
    public async Task CreateGuild_WithoutEnoughGold_ChargesNothing_AndFreesTheName()
    {
        using Harness h = Harness.Create(cost: 500);
        h.Wallet[Ann] = 100;
        h.Wallet[Bob] = 500;

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Create, null, "Dragons", "DRG").ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.InsufficientGold, "500");

        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Create, null, "dragons", "drg").ConfigureAwait(true);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildCreated);
        h.Social.GuildCount.Should().Be(1);
    }

    [Theory]
    [InlineData("ab", "AB")]
    [InlineData("Guild", "A")]
    [InlineData("Guild", "ABCDE")]
    [InlineData("Guild", "A-B")]
    [InlineData("Guild<3", "GG")]
    [InlineData("123", "GG")]
    [InlineData("the fuck guild", "GG")]
    [InlineData("Guild", "DM")]
    [InlineData("This name is far too long", "GG")]
    public async Task CreateGuild_InvalidNameOrTag_IsRefused(string name, string tag)
    {
        using Harness h = Harness.Create();

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Create, null, name, tag).ConfigureAwait(true);

        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.GuildNameInvalid);
        h.Social.GuildCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateGuild_VietnameseName_IsAccepted_AndADuplicateNameOrTagIsTaken()
    {
        using Harness h = Harness.Create();

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Create, null, "Rồng Lửa", "RL").ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Create, null, "RỒNG LỬA", "XY").ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Cid, GuildVerb.Create, null, "Other", "rl").ConfigureAwait(true);

        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.GuildCreated);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildNameTaken);
        h.LastNotice(Cid).Kind.Should().Be(SystemNoticeKind.GuildNameTaken);
    }

    [Fact]
    public async Task GuildInvite_Accepted_JoinsAsMember_AndEveryMemberIsTold()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Invite, "Bob", null, null).ConfigureAwait(true);
        SentNotice invite = h.ChatSink.Notices.Last(n => n.Kind == SystemNoticeKind.GuildInvite);
        invite.Recipients.Should().Equal(Bob);
        invite.Args.Should().Equal("Ann", "Knights");
        h.Chat.Answers.Answer(Bob, invite.NoticeId, accept: true);
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);

        h.ExpectNotice(Ann, SystemNoticeKind.GuildJoined, "Bob");
        GuildInfoView info = h.SocialSink.LastGuildInfo(Bob);
        info.MyRank.Should().Be(GuildRank.Member);
        info.Members.Select(static m => m.Name).Should().Equal("Ann", "Bob");
        info.Members.Select(static m => m.IsOnline).Should().Equal(true, true);
        (await h.Store.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Single().Members.Should().HaveCount(2);
    }

    [Fact]
    public async Task GuildInvite_AnsweredAfterItExpired_DoesNotJoin()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Invite, "Bob", null, null).ConfigureAwait(true);

        h.Time.Advance(TimeSpan.FromSeconds(61));
        h.Answer(Bob, SystemNoticeKind.GuildInvite, accept: true);

        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.OfferExpired);
        h.SocialSink.LastGuildInfo(Ann).Members.Select(static m => m.Name).Should().Equal("Ann");
    }

    [Fact]
    public async Task GuildInvite_WhenTheGuildIsFull_IsRefused()
    {
        Carbon.Application.Social.SocialStores store = TestWorld.EphemeralDatabase.Social;
        Guid annId = Guid.NewGuid();
        List<GuildMember> members = [new(annId, "Ann", GuildRank.Leader)];
        for (int i = 1; i < SocialLimits.MaxGuildMembers; i++)
        {
            members.Add(new GuildMember(Guid.NewGuid(), $"M{i}", GuildRank.Member));
        }

        await store.Guilds.SaveGuildAsync(new GuildRecord(Guid.NewGuid(), "Full House", "FH", DateTimeOffset.UnixEpoch, members)).ConfigureAwait(true);
        using Harness h = Harness.Create(store: store, annId: annId);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Invite, "Bob", null, null).ConfigureAwait(true);

        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.GuildFull);
    }

    [Fact]
    public async Task GuildChat_ReachesOnlyOnlineMembers_AndANonMemberIsRefused()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);

        await h.Router.SubmitAsync(Bob, ChatChannel.Guild, null, "hello guild").ConfigureAwait(true);
        await h.Router.SubmitAsync(Cid, ChatChannel.Guild, null, "let me in").ConfigureAwait(true);

        SentLine line = h.ChatSink.Lines.Should().ContainSingle().Subject;
        line.Channel.Should().Be(ChatChannel.Guild);
        line.Recipients.Should().BeEquivalentTo([Ann, Bob]);
        h.LastNotice(Cid).Kind.Should().Be(SystemNoticeKind.GuildUnavailable);
    }

    [Fact]
    public async Task Kick_Promote_Transfer_FollowTheRankRules()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);
        await h.JoinAsync(Ann, Cid).ConfigureAwait(true);

        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Kick, "Cid", null, null).ConfigureAwait(true);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildPermissionDenied);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Promote, "Bob", null, null).ConfigureAwait(true);
        h.SocialSink.LastGuildInfo(Bob).MyRank.Should().Be(GuildRank.Officer);

        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Kick, "Ann", null, null).ConfigureAwait(true);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildPermissionDenied);

        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Kick, "Cid", null, null).ConfigureAwait(true);
        h.ExpectNotice(Cid, SystemNoticeKind.GuildKicked, "Cid");
        h.SocialSink.LastGuildInfo(Cid).Name.Should().BeEmpty();
        h.SocialSink.Tags.Last().Should().BeEquivalentTo(new SentTags([Ann, Bob, Cid], false, ["Cid"], [string.Empty]));

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Leave, null, null, null).ConfigureAwait(true);
        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.GuildPermissionDenied);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.TransferLeader, "Bob", null, null).ConfigureAwait(true);
        h.SocialSink.LastGuildInfo(Bob).MyRank.Should().Be(GuildRank.Leader);
        h.SocialSink.LastGuildInfo(Ann).MyRank.Should().Be(GuildRank.Officer);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Leave, null, null, null).ConfigureAwait(true);
        h.SocialSink.LastGuildInfo(Ann).Name.Should().BeEmpty();
        h.SocialSink.LastGuildInfo(Bob).Members.Select(static m => m.Name).Should().Equal("Bob");
    }

    [Fact]
    public async Task Disband_RemovesEveryMember_TheTags_TheSavedRows_AndGuildChat()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);

        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Disband, null, null, null).ConfigureAwait(true);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildPermissionDenied);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Disband, null, null, null).ConfigureAwait(true);

        h.ExpectNotice(Bob, SystemNoticeKind.GuildDisbanded, "Knights");
        h.SocialSink.LastGuildInfo(Ann).Name.Should().BeEmpty();
        h.SocialSink.LastGuildInfo(Bob).Name.Should().BeEmpty();
        h.SocialSink.Tags.Last().Should().BeEquivalentTo(new SentTags([Ann, Bob, Cid], false, ["Ann", "Bob"], [string.Empty, string.Empty]));
        (await h.Store.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().BeEmpty();
        h.Social.GuildCount.Should().Be(0);

        await h.Router.SubmitAsync(Ann, ChatChannel.Guild, null, "anyone?").ConfigureAwait(true);
        h.LastNotice(Ann).Kind.Should().Be(SystemNoticeKind.GuildUnavailable);

        // The name and tag are free again.
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Create, null, "Knights", "KN").ConfigureAwait(true);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildCreated);
    }

    [Fact]
    public async Task StoreAwayForMoreThanFiveFlushes_LosesNothing()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        bool down = false;
        List<string> writes = [];
        db.BeforeWriteHook = (table, op) =>
        {
            if (down && table is "guilds" or "friends")
            {
                throw new InvalidOperationException("away");
            }
        };
        db.AfterWriteHook = (table, op) =>
        {
            if (table == "guilds" && op == "DELETE")
            {
                writes.Add("delete guild");
            }
            else if (table == "friends" && op == "DELETE")
            {
                writes.Add("remove friend");
            }
        };
        ErrorLog log = new();
        using Harness h = Harness.Create(store: db.Social, logger: log);
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.MakeFriendsAsync(Bob, Cid).ConfigureAwait(true);

        down = true;
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Disband, null, null, null).ConfigureAwait(true);
        await h.Social.Requests.FriendAsync(Bob, FriendVerb.Remove, "Cid").ConfigureAwait(true);
        for (int flush = 0; flush < 12; flush++)
        {
            h.Time.Advance(TimeSpan.FromSeconds(10));
            await h.Social.Flushing.FlushAsync().ConfigureAwait(true);
        }

        log.Errors.Should().Be(0);
        down = false;
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);
        writes.Should().BeEquivalentTo(["delete guild", "remove friend"]);
    }

    [Fact]
    public async Task FailingSave_HoldsBackOnlyItsOwnGuild_AndIsDroppedAfterAnHour()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        int tries = 0;
        List<string> writes = [];
        Harness? harness = null;
        DateTimeOffset start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        db.BeforeWriteHook = (table, op) =>
        {
            if (table == "guilds" && op == "UPSERT" && (tries == 0 || harness!.Time.Now > start))
            {
                tries++;
                throw new InvalidOperationException("never");
            }
        };
        db.AfterWriteHook = (table, op) =>
        {
            if (table == "guilds" && op == "UPSERT")
            {
                writes.Add("UPSERT");
            }
            else if (table == "guilds" && op == "DELETE")
            {
                writes.Add("delete");
            }
        };
        ErrorLog log = new();
        using Harness h = Harness.Create(store: db.Social, logger: log);
        harness = h;
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Disband, null, null, null).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Create, null, "Rangers", "RG").ConfigureAwait(true);

        tries.Should().Be(1, "the drain after a command does not try a failed save again");
        writes.Should().Equal(["UPSERT"], "another guild does not wait, the delete of the same guild does");

        h.Time.Advance(TimeSpan.FromSeconds(3599));
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);
        log.Errors.Should().Be(0);
        h.Time.Advance(TimeSpan.FromSeconds(1));
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);

        log.Errors.Should().Be(1);
        writes.Should().Equal("UPSERT", "delete");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlushAll_WithADeadStore_EndsAfterAboutTenSeconds_AndLogsWhatIsLeft(bool hangs)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        TaskCompletionSource never = new();
        if (hangs)
        {
            db.AsyncWriteGate = (_, _, _) => never.Task;
        }
        else
        {
            db.BeforeWriteHook = (_, _) => throw new InvalidOperationException("dead");
        }

        ErrorLog log = new();
        SkippingClock time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        using SocialParts social = new(new SocialRules(), new RecordingSocialSink(), Substitute.For<ISystemNoticeService>(),
            new ChatProfanityMask([]), db.Social, () => 0L, time: time, logger: log);
        social.Presence.OnPlayerEntered(Ann, Guid.NewGuid(), "Ann", 101UL);
        Task command = social.Requests.GuildAsync(Ann, GuildVerb.Create, null, "Knights", "KN").AsTask();
        DateTimeOffset start = time.GetUtcNow();

        await Eventually.CompletesAsync(social.Flushing.FlushAllAsync(TimeSpan.FromSeconds(10)), "the flush ends").ConfigureAwait(true);

        (time.GetUtcNow() - start).Should().BeCloseTo(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1));
        log.Errors.Should().Be(1);
        command.IsCompleted.Should().Be(!hangs);
    }

    // Every wait ends at once and moves the clock by its length.
    private sealed class ErrorLog : ILogger
    {
        public int Errors { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            this.Errors += logLevel == LogLevel.Error ? 1 : 0;
    }

    [Fact]
    public async Task Restart_RestoresGuildsAndFriends_FromTheStore()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);
        await h.MakeFriendsAsync(Ann, Cid).ConfigureAwait(true);

        using Harness restarted = Harness.Create(store: h.Store, annId: h.Id(Ann), bobId: h.Id(Bob), cidId: h.Id(Cid));

        GuildInfoView info = restarted.SocialSink.LastGuildInfo(Bob);
        info.Name.Should().Be("Knights");
        info.Members.Select(static m => m.Name).Should().Equal("Ann", "Bob");
        info.Members.Select(static m => m.Rank).Should().Equal(GuildRank.Leader, GuildRank.Member);
        restarted.SocialSink.LastFriendList(Cid).Names.Should().Equal("Ann");
        restarted.SocialSink.Tags.First(t => t.Replace && t.Recipients.SequenceEqual([Cid])).Names.Should().BeEquivalentTo(["Ann", "Bob"]);
    }

    [Fact]
    public async Task FriendVerbs_ToSelfOrUnknown_AreRefused()
    {
        using Harness h = Harness.Create();

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "ann").ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.MessageRejected);

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Request, "Zed").ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.PlayerNotFound, "Zed");

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Remove, "Bob").ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.PlayerNotFound, "Bob");
        h.ChatSink.Notices.Should().NotContain(n => n.Kind == SystemNoticeKind.FriendInvite);
    }

    [Fact]
    public async Task RemoveFriend_TellsBothSides_WhoWasRemoved()
    {
        using Harness h = Harness.Create();
        await h.MakeFriendsAsync(Ann, Bob).ConfigureAwait(true);

        await h.Social.Requests.FriendAsync(Ann, FriendVerb.Remove, "bob").ConfigureAwait(true);

        h.ExpectNotice(Ann, SystemNoticeKind.FriendRemoved, "Bob");
        h.ExpectNotice(Bob, SystemNoticeKind.FriendRemoved, "Ann");
    }

    [Fact]
    public async Task GuildInvite_ByAMemberOrOfAGuildedPlayer_IsRefused()
    {
        using Harness h = Harness.Create();
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Invite, "Bob", null, null).ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.NotInGuild);

        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);

        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Invite, "Cid", null, null).ConfigureAwait(true);
        h.ExpectNotice(Bob, SystemNoticeKind.GuildPermissionDenied);

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Invite, "Bob", null, null).ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.AlreadyInGuild, "Bob");
    }

    [Fact]
    public async Task Leave_ByTheOnlyMember_DisbandsTheGuild_AndClearsTheTag()
    {
        using Harness h = Harness.Create();
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Leave, null, null, null).ConfigureAwait(true);
        h.ExpectNotice(Ann, SystemNoticeKind.NotInGuild);

        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Leave, null, null, null).ConfigureAwait(true);

        h.ExpectNotice(Ann, SystemNoticeKind.GuildDisbanded, "Knights");
        h.SocialSink.LastGuildInfo(Ann).Name.Should().BeEmpty();
        h.SocialSink.Tags.Last().Should().BeEquivalentTo(new SentTags([Ann, Bob, Cid], false, ["Ann"], [string.Empty]));
        h.Social.GuildCount.Should().Be(0);
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);
        (await h.Store.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task OnPlayerLeft_ShowsTheMemberOffline_ToTheRestOfTheGuild()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);

        h.Leave(Bob);

        GuildInfoView info = h.SocialSink.LastGuildInfo(Ann);
        info.Members.Select(static m => m.Name).Should().Equal("Ann", "Bob");
        info.Members.Select(static m => m.IsOnline).Should().Equal(true, false);
        h.Social.GuildChannel.TryCollectGuildRecipients(Bob, []).Should().BeFalse("a player who left has no guild channel");
    }

    [Fact]
    public async Task MetadataLevelUpLastOnline_AndGuildNotice_UpdateAndRespectPermissions()
    {
        using Harness h = Harness.Create();
        await h.MakeFriendsAsync(Ann, Bob).ConfigureAwait(true);
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.JoinAsync(Ann, Bob).ConfigureAwait(true);

        // Power-up updates friend presence & guild info live without re-entering.
        h.Social.Presence.OnPlayerLevelChanged(Bob, h.Id(Bob), 4_200UL);
        h.SocialSink.LastPresenceMeta.Power.Should().Be(4_200UL);
        GuildInfoView afterLv = h.SocialSink.LastGuildInfo(Ann);
        afterLv.CreatedAtUnixMs.Should().Be(h.Time.Now.ToUnixTimeSeconds() * 1000L);
        afterLv.LeaderboardRank.Should().Be(1);
        afterLv.TotalPower.Should().Be(4_300UL);

        // Offline friend & member stamps LastOnlineUnixSeconds immediately.
        h.Time.Advance(TimeSpan.FromSeconds(120));
        long expectedLast = h.Time.Now.ToUnixTimeSeconds() * 1000L;
        h.Leave(Bob);
        h.SocialSink.LastPresenceMeta.Online.Should().BeFalse();
        h.SocialSink.LastPresenceMeta.LastOnlineAtUnixMs.Should().Be(expectedLast);

        // Leader edits guild notice (profanity masked); member cannot edit notice.
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.SetNotice, null, notice: "  Raid fuck at 20:00  ").ConfigureAwait(true);
        h.SocialSink.LastGuildInfo(Ann).Notice.Should().Be("Raid **** at 20:00");
        h.Enter(Bob);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.SetNotice, null, notice: "Hacked").ConfigureAwait(true);
        h.LastNotice(Bob).Kind.Should().Be(SystemNoticeKind.GuildPermissionDenied);
        h.SocialSink.LastGuildInfo(Ann).Notice.Should().Be("Raid **** at 20:00");
    }

    [Fact]
    public async Task GuildDirectory_RanksByPower_SearchesAndPaginates()
    {
        using Harness h = Harness.Create();
        h.Social.Presence.OnPlayerLevelChanged(Ann, h.Id(Ann), 1_000UL);
        h.Social.Presence.OnPlayerLevelChanged(Bob, h.Id(Bob), 2_500UL);
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.Create, null, "Alpha Squad", "ALP").ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Create, null, "Rồng Lửa", "RL").ConfigureAwait(true);

        await h.Social.Requests.RequestGuildDirectoryAsync(Cid, string.Empty, GuildDirectorySort.Rank, 0).ConfigureAwait(true);
        GuildDirectoryView dir = h.SocialSink.LastDirectory(Cid);
        dir.TotalAllGuilds.Should().Be(2);
        dir.Guilds.Select(static g => g.Rank).Should().Equal(1, 2);
        dir.Guilds.Select(static g => g.Tag).Should().Equal("RL", "ALP");
        dir.Guilds.Select(static g => g.TotalPower).Should().Equal(2_500UL, 1_000UL);

        await h.Social.Requests.RequestGuildDirectoryAsync(Cid, "alp", GuildDirectorySort.Rank, 0).ConfigureAwait(true);
        GuildDirectoryView filtered = h.SocialSink.LastDirectory(Cid);
        filtered.TotalGuilds.Should().Be(1);
        filtered.Guilds.Select(static g => g.Tag).Should().Equal("ALP");
    }

    [Fact]
    public async Task GuildApplications_ApplyCancelAcceptOfflineAndDecline_WorkAndCleanUp()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Create, null, "Rồng Lửa", "RL").ConfigureAwait(true);

        // Cid applies to KN and RL, cancels RL.
        await h.Social.Requests.GuildAsync(Cid, GuildVerb.Apply, null, guildTag: "KN").ConfigureAwait(true);
        h.LastNotice(Cid).Kind.Should().Be(SystemNoticeKind.GuildApplicationSent);
        h.SocialSink.LastApplications(Ann).Applicants.Select(static a => a.Name).Should().Equal("Cid");

        await h.Social.Requests.GuildAsync(Cid, GuildVerb.Apply, null, guildTag: "rl").ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Cid, GuildVerb.CancelApplication, null, guildTag: "RL").ConfigureAwait(true);
        h.LastNotice(Cid).Kind.Should().Be(SystemNoticeKind.GuildApplicationCancelled);
        h.SocialSink.LastApplications(Bob).Applicants.Select(static a => a.Name).Should().BeEmpty();

        // Cid logs off -> Ann still accepts Cid's application while Cid is offline!
        h.Leave(Cid);
        await h.Social.Requests.GuildAsync(Ann, GuildVerb.AcceptApplication, "Cid").ConfigureAwait(true);
        await h.Social.Flushing.FlushAsync().ConfigureAwait(true);

        h.SocialSink.LastApplications(Ann).Applicants.Select(static a => a.Name).Should().BeEmpty();
        h.SocialSink.LastGuildInfo(Ann).Members.Select(static m => m.Name).Should().BeEquivalentTo("Ann", "Cid");
        (await h.Store.Applications.LoadGuildApplicationsAsync().ConfigureAwait(true)).Should().BeEmpty();
    }

    private sealed record SentFriendList(string[] Names, bool[] Online);

    private sealed record SentPresence(ulong[] Recipients, string Name, bool Online);

    private sealed record SentPresenceMeta(string Name, bool Online, ulong Power, byte ClassId, long LastOnlineAtUnixMs);

    private sealed record SentTags(ulong[] Recipients, bool Replace, string[] Names, string[] Tags);

    private sealed record SentLine(ulong[] Recipients, ChatChannel Channel, string SenderName, string Text);

    private sealed record SentNotice(ulong[] Recipients, SystemNoticeKind Kind, string[] Args, uint NoticeId);

    [Fact]
    public async Task OnPlayerLeft_OfAnOlderConnection_LeavesTheNewOneOnline()
    {
        using Harness h = Harness.Create();
        await h.MakeFriendsAsync(Ann, Bob).ConfigureAwait(true);
        Guid annId = h.Id(Ann);
        const ulong AnnAgain = 4UL;
        h.Chat.Presence.OnPlayerEntered(AnnAgain, annId, "Ann", 104UL);
        h.Social.Presence.OnPlayerEntered(AnnAgain, annId, "Ann", 104UL);
        h.SocialSink.Presence.Clear();

        // The older session was ended without a report; its connection closes later.
        h.Leave(Ann);

        h.SocialSink.Presence.Should().BeEmpty("Ann is still online on the newer connection");
        await h.Social.Requests.GuildAsync(Cid, GuildVerb.Create, null, "Knights", "KN").ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Cid, GuildVerb.Invite, "Ann", null, null).ConfigureAwait(true);
        h.ChatSink.Notices.Should().Contain(n => n.Kind == SystemNoticeKind.GuildInvite && n.Recipients.Contains(AnnAgain));
    }

    [Fact]
    public async Task ReviewApplication_AcceptedWhileOffline_ShowsTheTimeOfTheApplicationAsTheLastVisit()
    {
        using Harness h = Harness.Create();
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Apply, null, null, "KN").ConfigureAwait(true);
        long applied = h.Time.Now.ToUnixTimeSeconds() * 1000L;
        h.Leave(Bob);
        h.Time.Advance(TimeSpan.FromHours(1));

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.AcceptApplication, "Bob", null, null).ConfigureAwait(true);

        LastOnlineOf(h.SocialSink.LastGuildInfo(Ann), "Bob").Should().Be(applied);
    }

    private static long LastOnlineOf(GuildInfoView info, string name) =>
        info.Members.Single(m => m.Name == name).LastOnlineAtUnixMs;

    [Fact]
    public async Task ReviewApplication_AcceptedWhileOffline_ShowsTheTimeOfTheSavedCharacter()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        Guid accountId = Guid.NewGuid();
        Guid bobId = Guid.NewGuid();
        using Harness h = Harness.Create(bobId: bobId, characters: db.Characters);
        await h.CreateGuildAsync(Ann).ConfigureAwait(true);
        await h.Social.Requests.GuildAsync(Bob, GuildVerb.Apply, null, null, "KN").ConfigureAwait(true);
        h.Leave(Bob);
        long seen = h.Time.Now.ToUnixTimeSeconds() + 60L;
        (await db.Accounts.TryCreateAsync(new AccountRecord(accountId, "bob", "BOB", new Carbon.Abstractions.Security.PasswordVerifier(string.Empty), h.Time.Now, IsBanned: false)).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord row = new(bobId, accountId, "Bob", 0UL, default, 0f, 0f, 1f, 1f, 0, [], h.Time.Now, LastOnlineUtcMs: seen * 1000L);
        (await db.Characters.TryCreateAsync(row).ConfigureAwait(true)).Should().BeTrue();

        await h.Social.Requests.GuildAsync(Ann, GuildVerb.AcceptApplication, "Bob", null, null).ConfigureAwait(true);

        LastOnlineOf(h.SocialSink.LastGuildInfo(Ann), "Bob").Should().Be(seen * 1000L);
    }

    private sealed class RecordingSocialSink : ISocialOutboundSink
    {
        public List<(ulong Connection, SentFriendList List)> FriendLists { get; } = [];

        public List<SentPresence> Presence { get; } = [];

        public SentPresenceMeta LastPresenceMeta { get; private set; } = new(string.Empty, false, 1, 255, 0L);

        public List<(ulong Connection, GuildInfoView Info)> GuildInfos { get; } = [];

        public List<SentTags> Tags { get; } = [];

        public List<(ulong Connection, GuildDirectoryView View)> Directories { get; } = [];

        public List<(ulong Connection, GuildApplicationsView View)> Applications { get; } = [];

        public void SendFriendListChangedEvent(ulong connectionId, FriendListView view) =>
            this.FriendLists.Add((connectionId, new SentFriendList([.. view.Friends.Select(static f => f.Name)], [.. view.Friends.Select(static f => f.IsOnline)])));

        public void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, FriendWire shown)
        {
            this.LastPresenceMeta = new SentPresenceMeta(shown.Name, shown.IsOnline, shown.Power, (byte)shown.ClassId, shown.LastOnlineAtUnixMs);
            this.Presence.Add(new SentPresence(recipientConnectionIds.ToArray(), shown.Name, shown.IsOnline));
        }

        public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info) => this.GuildInfos.Add((connectionId, info));

        public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, GuildTagWire[] tags) =>
            this.Tags.Add(new SentTags(recipientConnectionIds.ToArray(), replace, [.. tags.Select(static t => t.Name)], [.. tags.Select(static t => t.Tag)]));

        public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view) =>
            this.Directories.Add((connectionId, view));

        public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view)
        {
        }

        public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
        {
        }

        public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
        {
            foreach (ulong cid in recipientConnectionIds)
            {
                this.Applications.Add((cid, view));
            }
        }

        public SentFriendList LastFriendList(ulong connection) => this.FriendLists.Last(f => f.Connection == connection).List;

        public GuildInfoView LastGuildInfo(ulong connection) => this.GuildInfos.Last(g => g.Connection == connection).Info;

        public GuildDirectoryView LastDirectory(ulong connection) => this.Directories.Last(d => d.Connection == connection).View;

        public GuildApplicationsView LastApplications(ulong connection) => this.Applications.Last(a => a.Connection == connection).View;
    }

    private sealed class RecordingChatSink : IChatOutboundSink
    {
        public List<SentLine> Lines { get; } = [];

        public List<SentNotice> Notices { get; } = [];

        public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing) =>
            this.Lines.Add(new SentLine(recipientConnectionIds.ToArray(), channel, senderName, text));

        public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId) =>
            this.Notices.Add(new SentNotice(recipientConnectionIds.ToArray(), kind, args, noticeId));

        public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
        {
        }
    }

    private sealed class NoNearby : INearbyPlayerQuery
    {
        public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) => ValueTask.FromResult(false);
    }

    private sealed class FakeGold : IGoldFeeCollector
    {
        private readonly Dictionary<ulong, long> _gold = [];

        public long this[ulong connectionId]
        {
            get => _gold.GetValueOrDefault(connectionId);
            set => _gold[connectionId] = value;
        }

        public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold)
        {
            if (this[connectionId] < gold)
            {
                return ValueTask.FromResult(false);
            }

            this[connectionId] -= gold;
            return ValueTask.FromResult(true);
        }
    }

    private sealed class Harness : IDisposable
    {
        private readonly CarbonDatabase? _ownedDatabase;
        private readonly Dictionary<ulong, (Guid Id, string Name)> _players = [];

        private Harness(SocialRules rules, Carbon.Application.Social.SocialStores store, CarbonDatabase? ownedDatabase, long cost, Guid annId, Guid bobId, Guid cidId, ILogger? logger, CharacterStore? characters)
        {
            _ownedDatabase = ownedDatabase;
            this.Store = store;
            this.Chat = new ChatParts(new ChatRules(), this.ChatSink, null, this.Time);
            this.Social = new SocialParts(rules, this.SocialSink, this.Chat.Notices, new ChatProfanityMask(["fuck", "dm"]), store, () => cost, this.Chat.BlockLists, this.Wallet, this.Time, logger: logger, characters: characters);
            this.Router = this.Chat.Router(new NoNearby(), this.Social.GuildChannel);
            this.Social.Load(store.Guilds.LoadGuildsAsync().GetAwaiter().GetResult());
            _players[Ann] = (annId, "Ann");
            _players[Bob] = (bobId, "Bob");
            _players[Cid] = (cidId, "Cid");
            this.Enter(Ann);
            this.Enter(Bob);
            this.Enter(Cid);
        }

        public Carbon.Application.Social.SocialStores Store { get; }

        public RecordingChatSink ChatSink { get; } = new();

        public RecordingSocialSink SocialSink { get; } = new();

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

        public FakeGold Wallet { get; } = new();

        public ChatParts Chat { get; }

        public ChatRouter Router { get; }

        public SocialParts Social { get; }

        public static Harness Create(SocialRules? rules = null, Carbon.Application.Social.SocialStores? store = null, long cost = 0, Guid? annId = null, Guid? bobId = null, Guid? cidId = null, ILogger? logger = null, CharacterStore? characters = null)
        {
            CarbonDatabase? owned = store is null ? CarbonDatabase.CreateInMemory() : null;
            return new(rules ?? new SocialRules(), store ?? owned!.Social, owned, cost, annId ?? Guid.NewGuid(), bobId ?? Guid.NewGuid(), cidId ?? Guid.NewGuid(), logger, characters);
        }

        public void Dispose() => _ownedDatabase?.Dispose();

        public Guid Id(ulong connection) => _players[connection].Id;

        public void Enter(ulong connection)
        {
            (Guid id, string name) = _players[connection];
            this.Chat.Presence.OnPlayerEntered(connection, id, name, 100UL + connection);
            this.Social.Presence.OnPlayerEntered(connection, id, name, 100UL + connection);
        }

        public void Leave(ulong connection)
        {
            this.Chat.Presence.OnPlayerLeft(connection);
            this.Social.Presence.OnPlayerLeft(connection);
        }

        public void ExpectNotice(ulong connection, SystemNoticeKind kind, params string[] args)
        {
            SentNotice notice = this.LastNotice(connection);
            notice.Kind.Should().Be(kind);
            notice.Args.Should().Equal(args);
        }

        public SentNotice LastNotice(ulong connection) => this.ChatSink.Notices.Last(n => n.Recipients.Contains(connection));

        public void Answer(ulong connection, SystemNoticeKind kind, bool accept)
        {
            SentNotice offer = this.ChatSink.Notices.Last(n => n.Kind == kind && n.Recipients.Contains(connection));
            offer.NoticeId.Should().NotBe(0U);
            this.Chat.Answers.Answer(connection, offer.NoticeId, accept);
        }

        public async Task MakeFriendsAsync(ulong a, ulong b)
        {
            await this.Social.Requests.FriendAsync(a, FriendVerb.Request, _players[b].Name).ConfigureAwait(true);
            this.Answer(b, SystemNoticeKind.FriendInvite, accept: true);
            await this.Social.Flushing.FlushAsync().ConfigureAwait(true);
        }

        public async Task CreateGuildAsync(ulong leader)
        {
            await this.Social.Requests.GuildAsync(leader, GuildVerb.Create, null, "Knights", "KN").ConfigureAwait(true);
            this.LastNotice(leader).Kind.Should().Be(SystemNoticeKind.GuildCreated);
        }

        public async Task JoinAsync(ulong inviter, ulong invitee)
        {
            await this.Social.Requests.GuildAsync(inviter, GuildVerb.Invite, _players[invitee].Name, null, null).ConfigureAwait(true);
            this.Answer(invitee, SystemNoticeKind.GuildInvite, accept: true);
            await this.Social.Flushing.FlushAsync().ConfigureAwait(true);
        }
    }
}
