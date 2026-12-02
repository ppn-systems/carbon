// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Social;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// Friends and guilds (ADR-060): sends <see cref="FriendCommand"/> and <see cref="GuildCommand"/>, and turns the
/// <see cref="FriendList"/>, <see cref="FriendPresence"/>, <see cref="GuildInfo"/> and <see cref="GuildTagSync"/> pushes
/// (network thread) into an immutable <see cref="SocialSnapshot"/> and a name-to-tag map the UI reads.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class SocialSession(Func<TcpSession?> tcp) : ISocialSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _gate = new();
    private readonly Dictionary<string, string> _tags = new(StringComparer.OrdinalIgnoreCase);
    private SocialSnapshot _snapshot = SocialSnapshot.Empty;

    /// <inheritdoc/>
    public SocialSnapshot Snapshot => Volatile.Read(ref _snapshot);

    /// <inheritdoc/>
    public string GetGuildTag(string playerName)
    {
        if (string.IsNullOrEmpty(playerName))
        {
            return string.Empty;
        }

        lock (_gate)
        {
            return _tags.TryGetValue(playerName, out string? tag) ? tag : string.Empty;
        }
    }

    /// <inheritdoc/>
    public bool TryFriend(FriendAction action, string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName) || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<FriendCommand>(session, p =>
        {
            p.Action = action;
            p.TargetName = targetName.Trim();
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryGuild(GuildAction action, string targetName, string guildName = "", string guildTag = "")
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<GuildCommand>(session, p =>
        {
            p.Action = action;
            p.TargetName = targetName?.Trim() ?? string.Empty;
            p.GuildName = guildName ?? string.Empty;
            p.GuildTag = guildTag?.Trim() ?? string.Empty;
        });
        return true;
    }

    /// <summary>Takes a pushed friend list (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnFriendList(FriendList pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] names = pkt.Names ?? [];
        byte[] online = pkt.Online ?? [];
        FriendEntry[] friends = new FriendEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            friends[i] = new FriendEntry(names[i] ?? string.Empty, i < online.Length && online[i] != 0);
        }

        lock (_gate)
        {
            this.Publish(_snapshot with { Friends = SortFriends(friends) });
        }
    }

    /// <summary>Takes a friend's presence change (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnFriendPresence(FriendPresence pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            IReadOnlyList<FriendEntry> current = _snapshot.Friends;
            FriendEntry[] friends = new FriendEntry[current.Count];
            bool found = false;
            for (int i = 0; i < friends.Length; i++)
            {
                FriendEntry f = current[i];
                if (string.Equals(f.Name, pkt.Name, StringComparison.OrdinalIgnoreCase))
                {
                    f = f with { Online = pkt.Online };
                    found = true;
                }

                friends[i] = f;
            }

            if (found)
            {
                this.Publish(_snapshot with { Friends = SortFriends(friends) });
            }
        }
    }

    /// <summary>Takes the pushed guild state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildInfo(GuildInfo pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] names = pkt.MemberNames ?? [];
        byte[] ranks = pkt.MemberRanks ?? [];
        byte[] online = pkt.MemberOnline ?? [];
        GuildMemberEntry[] members = new GuildMemberEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            GuildRank rank = i < ranks.Length ? (GuildRank)ranks[i] : GuildRank.Member;
            members[i] = new GuildMemberEntry(names[i] ?? string.Empty, rank, i < online.Length && online[i] != 0);
        }

        Array.Sort(members, static (a, b) =>
        {
            int c = b.Online.CompareTo(a.Online);
            c = c != 0 ? c : b.Rank.CompareTo(a.Rank);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        lock (_gate)
        {
            this.Publish(_snapshot with
            {
                GuildName = pkt.Name ?? string.Empty,
                GuildTag = pkt.Tag ?? string.Empty,
                MyRank = pkt.MyRank,
                Members = members,
                CreateCostGold = pkt.CreateCostGold,
            });
        }
    }

    /// <summary>Takes pushed guild tags (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildTagSync(GuildTagSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] names = pkt.Names ?? [];
        string[] tags = pkt.Tags ?? [];
        lock (_gate)
        {
            if (pkt.Replace)
            {
                _tags.Clear();
            }

            for (int i = 0; i < names.Length; i++)
            {
                string tag = i < tags.Length ? tags[i] ?? string.Empty : string.Empty;
                if (tag.Length == 0)
                {
                    _ = _tags.Remove(names[i] ?? string.Empty);
                }
                else if (!string.IsNullOrEmpty(names[i]))
                {
                    _tags[names[i]] = tag;
                }
            }
        }
    }

    private static FriendEntry[] SortFriends(FriendEntry[] friends)
    {
        Array.Sort(friends, static (a, b) =>
        {
            int c = b.Online.CompareTo(a.Online);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return friends;
    }

    private void Publish(SocialSnapshot next) => Volatile.Write(ref _snapshot, next with { Revision = _snapshot.Revision + 1 });

    private TcpSession? Connected() => _tcp() is { IsConnected: true } session ? session : null;

    private static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path; the command is simply not sent.
        }
    }
}
