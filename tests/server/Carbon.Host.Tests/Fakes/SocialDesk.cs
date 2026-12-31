// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Testing;

namespace Carbon.Host.Tests.Fakes;

/// <summary>Chat and friends over stores a test chooses, with three players and everything sent to them.</summary>
internal sealed class SocialDesk
{
    public const ulong Ann = 1UL;
    public const ulong Bob = 2UL;
    public const ulong Cid = 3UL;

    private readonly Dictionary<ulong, (Guid Id, string Name)> _players = new()
    {
        [Ann] = (Guid.NewGuid(), "Ann"),
        [Bob] = (Guid.NewGuid(), "Bob"),
        [Cid] = (Guid.NewGuid(), "Cid"),
    };

    public SocialDesk(SocialStores? stores = null, ChatModerationStore? moderation = null, GuildVaultStore? vault = null)
    {
        this.Chat = new ChatParts(new ChatRules(), this.Sink, moderation, this.Time);
        this.Social = new SocialParts(
            new SocialRules(),
            this.Sink,
            this.Chat.Notices,
            new ChatProfanityMask([]),
            stores ?? TestWorld.EphemeralDatabase.Social,
            () => 0L,
            this.Chat.BlockLists,
            time: this.Time,
            vault: vault);
    }

    public TimerClock Time { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    public Recorder Sink { get; } = new();

    public ChatParts Chat { get; }

    public SocialParts Social { get; }

    public Guid Id(ulong connection) => _players[connection].Id;

    public SocialDesk EnterAll()
    {
        this.Enter(Ann);
        this.Enter(Bob);
        this.Enter(Cid);
        return this;
    }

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

    public void Reenter(ulong connection)
    {
        this.Leave(connection);
        this.Enter(connection);
    }

    /// <summary>Asks and accepts; the friendship is written as far as the store lets it.</summary>
    public void Befriend(ulong a, ulong b)
    {
        _ = this.Social.Requests.FriendAsync(a, FriendVerb.Request, _players[b].Name).AsTask();
        uint offer = this.Sink.Notices.Last(n => n.Kind == SystemNoticeKind.FriendInvite && n.Connection == b).NoticeId;
        this.Chat.Answers.Answer(b, offer, accept: true);
    }

    /// <summary>What was sent, read back by the test.</summary>
    internal sealed class Recorder : ISocialOutboundSink, IChatOutboundSink
    {
        private readonly Lock _gate = new();

        public List<(ulong Connection, string[] Names)> FriendLists { get; } = [];

        public List<(ulong Connection, SystemNoticeKind Kind, uint NoticeId)> Notices { get; } = [];

        public List<ulong> Lines { get; } = [];

        public string[]? LastFriendList(ulong connection)
        {
            lock (_gate)
            {
                return this.FriendLists.LastOrDefault(l => l.Connection == connection).Names;
            }
        }

        public int FriendListCount(ulong connection)
        {
            lock (_gate)
            {
                return this.FriendLists.Count(l => l.Connection == connection);
            }
        }

        public IEnumerable<SystemNoticeKind> NoticesTo(ulong connection)
        {
            lock (_gate)
            {
                return [.. this.Notices.Where(n => n.Connection == connection).Select(n => n.Kind)];
            }
        }

        public void SendFriendListChangedEvent(ulong connectionId, FriendListView view)
        {
            lock (_gate)
            {
                this.FriendLists.Add((connectionId, [.. view.Friends.Select(static f => f.Name)]));
            }
        }

        public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId)
        {
            lock (_gate)
            {
                foreach (ulong connection in recipientConnectionIds)
                {
                    this.Notices.Add((connection, kind, noticeId));
                }
            }
        }

        public void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, FriendWire shown)
        {
        }

        public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info)
        {
        }

        public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, GuildTagWire[] tags)
        {
        }

        public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
        {
        }

        public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view)
        {
        }

        public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
        {
        }

        public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
        {
        }

        public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing)
        {
            lock (_gate)
            {
                this.Lines.Add(senderId);
            }
        }

        public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
        {
        }
    }
}
