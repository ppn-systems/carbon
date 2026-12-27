// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Social.Guilds;

namespace Carbon.Host.Tests;

/// <summary>What a change of a guild sends and saves, and in which order.</summary>
public sealed class GuildMessageOrderTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;
    private const ulong Dee = 4UL;

    [Fact]
    public async Task Founding_SendsNoticeInfoTagsApplicationUpdates_ThenSaves()
    {
        Script s = new();
        await s.DoAsync(Dee, GuildAction.Create, guildName: "Rangers", tag: "RG").ConfigureAwait(true);
        await s.DoAsync(Ann, GuildAction.Apply, tag: "RG").ConfigureAwait(true);
        s.Clear();

        await s.DoAsync(Ann, GuildAction.Create, guildName: "Knights", tag: "KN").ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildCreated(Knights,KN)",
            "info[1] Knights Leader: Ann=Leader",
            "tags[1,2,3,4] Ann=KN",
            "apps[4] -",
            "store forget applications of Ann",
            "store guild Knights: Ann=Leader | ''");
    }

    [Fact]
    public async Task AcceptedInvitation_SendsNoticeInfoTagsApplicationUpdates_ThenSaves()
    {
        Script s = new();
        await s.FoundAsync(Ann, "Knights", "KN").ConfigureAwait(true);
        await s.FoundAsync(Dee, "Rangers", "RG").ConfigureAwait(true);
        await s.DoAsync(Bob, GuildAction.Apply, tag: "RG").ConfigureAwait(true);
        await s.DoAsync(Ann, GuildAction.Invite, "Bob").ConfigureAwait(true);
        s.Clear();

        await s.AcceptOfferAsync(Bob).ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildJoined(Bob)",
            "notice[2] GuildJoined(Bob)",
            "info[1] Knights Leader: Ann=Leader,Bob=Member",
            "info[2] Knights Member: Ann=Leader,Bob=Member",
            "tags[1,2,3,4] Bob=KN",
            "apps[4] -",
            "store forget applications of Bob",
            "store guild Knights: Ann=Leader,Bob=Member | ''");
    }

    [Fact]
    public async Task Leaving_SendsNoticeInfoEmptyApplicationsEmptyInfoTags_ThenSaves()
    {
        Script s = new();
        await s.GuildOfThreeAsync().ConfigureAwait(true);

        await s.DoAsync(Cid, GuildAction.Leave).ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildLeft(Cid)",
            "notice[2] GuildLeft(Cid)",
            "notice[3] GuildLeft(Cid)",
            "info[1] Knights Leader: Ann=Leader,Bob=Member",
            "info[2] Knights Member: Ann=Leader,Bob=Member",
            "apps[3] -",
            "info[3] none",
            "tags[1,2,3,4] Cid=",
            "store guild Knights: Ann=Leader,Bob=Member | ''");
    }

    [Fact]
    public async Task LeavingAlone_SendsDisbandNoticeEmptyApplicationsEmptyInfoTags_ThenSaves()
    {
        Script s = new();
        await s.FoundAsync(Ann, "Knights", "KN").ConfigureAwait(true);
        s.Clear();

        await s.DoAsync(Ann, GuildAction.Leave).ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildDisbanded(Knights)",
            "apps[1] -",
            "info[1] none",
            "tags[1,2,3,4] Ann=",
            "store delete guild");
    }

    [Fact]
    public async Task Kick_SendsNoticeInfoEmptyInfoEmptyApplicationsTags_ThenSaves()
    {
        Script s = new();
        await s.GuildOfThreeAsync().ConfigureAwait(true);

        await s.DoAsync(Ann, GuildAction.Kick, "Cid").ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildKicked(Cid)",
            "notice[2] GuildKicked(Cid)",
            "notice[3] GuildKicked(Cid)",
            "info[1] Knights Leader: Ann=Leader,Bob=Member",
            "info[2] Knights Member: Ann=Leader,Bob=Member",
            "info[3] none",
            "apps[3] -",
            "tags[1,2,3,4] Cid=",
            "store guild Knights: Ann=Leader,Bob=Member | ''");
    }

    [Fact]
    public async Task PromoteAndDemote_SendNoticeInfoApplicationViewToTheTarget_ThenSaves()
    {
        Script s = new();
        await s.GuildOfThreeAsync().ConfigureAwait(true);
        await s.DoAsync(Dee, GuildAction.Apply, tag: "KN").ConfigureAwait(true);
        s.Clear();

        await s.DoAsync(Ann, GuildAction.Promote, "Bob").ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildRankChanged(Bob,2)",
            "notice[2] GuildRankChanged(Bob,2)",
            "notice[3] GuildRankChanged(Bob,2)",
            "info[1] Knights Leader: Ann=Leader,Bob=Officer,Cid=Member",
            "info[2] Knights Officer: Ann=Leader,Bob=Officer,Cid=Member",
            "info[3] Knights Member: Ann=Leader,Bob=Officer,Cid=Member",
            "apps[2] Dee",
            "store guild Knights: Ann=Leader,Bob=Officer,Cid=Member | ''");
        s.Clear();

        await s.DoAsync(Ann, GuildAction.Demote, "Bob").ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildRankChanged(Bob,1)",
            "notice[2] GuildRankChanged(Bob,1)",
            "notice[3] GuildRankChanged(Bob,1)",
            "info[1] Knights Leader: Ann=Leader,Bob=Member,Cid=Member",
            "info[2] Knights Member: Ann=Leader,Bob=Member,Cid=Member",
            "info[3] Knights Member: Ann=Leader,Bob=Member,Cid=Member",
            "apps[2] -",
            "store guild Knights: Ann=Leader,Bob=Member,Cid=Member | ''");
    }

    [Fact]
    public async Task NewLead_SendsNoticeInfoApplicationViewToTheTarget_ThenSaves()
    {
        Script s = new();
        await s.GuildOfThreeAsync().ConfigureAwait(true);
        await s.DoAsync(Dee, GuildAction.Apply, tag: "KN").ConfigureAwait(true);
        s.Clear();

        await s.DoAsync(Ann, GuildAction.TransferLeader, "Bob").ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildLeaderChanged(Bob)",
            "notice[2] GuildLeaderChanged(Bob)",
            "notice[3] GuildLeaderChanged(Bob)",
            "info[1] Knights Officer: Ann=Officer,Bob=Leader,Cid=Member",
            "info[2] Knights Leader: Ann=Officer,Bob=Leader,Cid=Member",
            "info[3] Knights Member: Ann=Officer,Bob=Leader,Cid=Member",
            "apps[2] Dee",
            "store guild Knights: Ann=Officer,Bob=Leader,Cid=Member | ''");
    }

    [Fact]
    public async Task SetNotice_SendsNoticeInfo_ThenSaves()
    {
        Script s = new();
        await s.GuildOfThreeAsync().ConfigureAwait(true);

        await s.Social.Requests.GuildAsync(Ann, GuildAction.SetNotice, null, notice: "Raid at dusk").ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildNoticeUpdated(Ann)",
            "notice[2] GuildNoticeUpdated(Ann)",
            "notice[3] GuildNoticeUpdated(Ann)",
            "info[1] Knights Leader: Ann=Leader,Bob=Member,Cid=Member",
            "info[2] Knights Member: Ann=Leader,Bob=Member,Cid=Member",
            "info[3] Knights Member: Ann=Leader,Bob=Member,Cid=Member",
            "store guild Knights: Ann=Leader,Bob=Member,Cid=Member | 'Raid at dusk'");
    }

    [Fact]
    public async Task Disband_SendsNoticeEmptyInfoAndApplicationsPerMemberTags_ThenSaves()
    {
        Script s = new();
        await s.GuildOfThreeAsync().ConfigureAwait(true);

        await s.DoAsync(Ann, GuildAction.Disband).ConfigureAwait(true);

        s.Log.Should().Equal(
            "notice[1] GuildDisbanded(Knights)",
            "notice[2] GuildDisbanded(Knights)",
            "notice[3] GuildDisbanded(Knights)",
            "info[1] none",
            "apps[1] -",
            "info[2] none",
            "apps[2] -",
            "info[3] none",
            "apps[3] -",
            "tags[1,2,3,4] Ann=,Bob=,Cid=",
            "store delete guild");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AcceptedApplication_SendsNoticesInfoTagsApplications_ThenSaves(bool online)
    {
        Script s = new();
        await s.FoundAsync(Ann, "Knights", "KN").ConfigureAwait(true);
        await s.FoundAsync(Dee, "Rangers", "RG").ConfigureAwait(true);
        await s.DoAsync(Bob, GuildAction.Apply, tag: "KN").ConfigureAwait(true);
        await s.DoAsync(Bob, GuildAction.Apply, tag: "RG").ConfigureAwait(true);
        if (!online)
        {
            s.Social.Presence.OnPlayerLeft(Bob);
        }

        s.Clear();

        await s.DoAsync(Ann, GuildAction.AcceptApplication, "Bob").ConfigureAwait(true);

        List<string> expected = ["notice[1] GuildJoined(Bob)"];
        if (online)
        {
            expected.Add("notice[2] GuildJoined(Bob)");
            expected.Add("notice[2] GuildApplicationAccepted(Knights)");
        }

        expected.Add("info[1] Knights Leader: Ann=Leader,Bob=Member");
        if (online)
        {
            expected.Add("info[2] Knights Member: Ann=Leader,Bob=Member");
        }

        expected.Add(online ? "tags[1,2,3,4] Bob=KN" : "tags[1,3,4] Bob=KN");
        expected.Add("apps[1] -");
        expected.Add("apps[4] -");
        expected.Add("store forget applications of Bob");
        expected.Add("store guild Knights: Ann=Leader,Bob=Member | ''");
        s.Log.Should().Equal(expected);
    }

    /// <summary>Four players and one log of every packet, notice and write, in the order they happen.</summary>
    private sealed class Script
    {
        private static readonly string[] s_names = ["Ann", "Bob", "Cid", "Dee"];
        private readonly Dictionary<Guid, string> _ids = [];
        private readonly ChatParts _chat;
        private uint _offer;

        public Script()
        {
            Recorder recorder = new(this);
            TimeProvider time = new ManualClock(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
            _chat = new ChatParts(new ChatRules(), recorder, null, () => 7UL, time);
            this.Social = new SocialParts(
                new SocialRules(), recorder, _chat.Notices, new ChatProfanityMask([]), recorder.AsStores(), () => 0L, _chat.BlockLists, Substitute.For<IGoldFeeCollector>(), time);
            for (int i = 0; i < s_names.Length; i++)
            {
                Guid id = new(i + 1, 0, 0, new byte[8]);
                _ids[id] = s_names[i];
                _chat.Presence.OnPlayerEntered((ulong)(i + 1), id, s_names[i], (ulong)(101 + i));
                this.Social.Presence.OnPlayerEntered((ulong)(i + 1), id, s_names[i], (ulong)(101 + i));
            }
        }

        public SocialParts Social { get; }

        public List<string> Log { get; } = [];

        public void Clear() => this.Log.Clear();

        public async Task DoAsync(ulong who, GuildAction action, string? target = null, string? guildName = null, string? tag = null) =>
            await this.Social.Requests.GuildAsync(who, action, target, guildName, tag).ConfigureAwait(true);

        public Task FoundAsync(ulong who, string guildName, string tag) => this.DoAsync(who, GuildAction.Create, guildName: guildName, tag: tag);

        public async Task AcceptOfferAsync(ulong who)
        {
            _chat.Answers.Answer(who, _offer, accept: true);
            await this.Social.Flushing.FlushAsync().ConfigureAwait(true);
        }

        /// <summary>Ann leads, Bob and Cid are members; the log starts empty.</summary>
        public async Task GuildOfThreeAsync()
        {
            await this.FoundAsync(Ann, "Knights", "KN").ConfigureAwait(true);
            foreach (ulong who in new[] { Bob, Cid })
            {
                await this.DoAsync(Ann, GuildAction.Invite, s_names[who - 1]).ConfigureAwait(true);
                await this.AcceptOfferAsync(who).ConfigureAwait(true);
            }

            this.Clear();
        }

        private static string List(ReadOnlySpan<ulong> ids) => string.Join(',', ids.ToArray());

        private static string Members(IEnumerable<GuildMember> members) => string.Join(',', members.Select(m => $"{m.Name}={m.Rank}"));

        private sealed class Recorder(Script script) : ISocialOutboundSink, IChatOutboundSink, ISocialStoreDouble
        {
            public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
            {
                if (noticeId != 0U)
                {
                    script._offer = noticeId;
                }

                script.Log.Add($"notice[{List(recipientConnectionIds)}] {kind}({string.Join(',', args)})");
            }

            public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing)
            {
            }

            public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
            {
            }

            public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
            {
            }

            public void SendFriendListChangedEvent(ulong connectionId, FriendListView view)
            {
            }

            public void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string name, bool online, ulong power, byte classId, long lastOnlineUnixSeconds)
            {
            }

            public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info) => script.Log.Add(info.Name.Length == 0
                ? $"info[{connectionId}] none"
                : $"info[{connectionId}] {info.Name} {info.MyRank}: {string.Join(',', info.MemberNames.Zip(info.MemberRanks, (n, r) => $"{n}={(GuildRank)r}"))}");

            public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags) =>
                script.Log.Add($"tags[{List(recipientConnectionIds)}] {string.Join(',', names.Zip(tags, (n, t) => $"{n}={t}"))}");

            public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
            {
            }

            public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view)
            {
            }

            public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
            {
            }

            public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view) =>
                script.Log.Add($"apps[{List(recipientConnectionIds)}] {(view.ApplicantNames.Length == 0 ? "-" : string.Join(',', view.ApplicantNames))}");

            public Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default) =>
                Task.FromResult<IReadOnlyList<FriendRecord>>([]);

            public Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default) => this.Write("friends");

            public Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default) => this.Write("unfriend");

            public Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<GuildRecord>>([]);

            public Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default) =>
                this.Write($"guild {guild.Name}: {Members(guild.Members)} | '{guild.Notice}'");

            public Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default) => this.Write("delete guild");

            public Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default) =>
                Task.FromResult<IReadOnlyList<GuildApplicationRecord>>([]);

            public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default) =>
                this.Write($"application of {application.CharacterName}");

            public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default) =>
                this.Write($"delete application of {script._ids[characterId]}");

            public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default) =>
                this.Write($"forget applications of {script._ids[characterId]}");

            private Task Write(string what)
            {
                script.Log.Add("store " + what);
                return Task.CompletedTask;
            }
        }
    }
}
