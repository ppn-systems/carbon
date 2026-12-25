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
/// <param name="vaultReached">Told that the player reaches for the guild chest.</param>
/// <param name="titleOf">Gets the title id a player shows; absent in tools that show no titles.</param>
public sealed class SocialSession(Func<TcpSession?> tcp, Action vaultReached, Func<string, string>? titleOf = null) : ISocialSession
{
    private readonly Func<string, string>? _titleOf = titleOf;
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _gate = new();
    private readonly Dictionary<string, string> _tags = new(StringComparer.OrdinalIgnoreCase);
    private SocialSnapshot _snapshot = SocialSnapshot.Empty;
    private readonly GuildVaultSession _vault = new(tcp, vaultReached);

    /// <inheritdoc/>
    public IGuildVaultSession Vault => _vault;

    /// <summary>Gets the vault session that takes the server's pushes.</summary>
    internal GuildVaultSession VaultPushes => _vault;

    /// <inheritdoc/>
    public SocialSnapshot Snapshot => Volatile.Read(ref _snapshot);

    /// <inheritdoc/>
    public string GetPlayerTitle(string playerName) => _titleOf?.Invoke(playerName) ?? string.Empty;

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
    public bool TryGuild(GuildAction action, string targetName, string guildName = "", string guildTag = "", string notice = "")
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
            p.Notice = notice ?? string.Empty;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryRequestGuildDirectory(string searchQuery = "", GuildDirectorySort sort = GuildDirectorySort.Rank, ushort page = 0)
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<GuildDirectoryRequest>(session, p =>
        {
            p.SearchQuery = searchQuery?.Trim() ?? string.Empty;
            p.Sort = sort;
            p.Page = page;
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
        ulong[] powers = pkt.Powers ?? [];
        byte[] classIds = pkt.ClassIds ?? [];
        long[] lastOnline = pkt.LastOnlineUnixSeconds ?? [];
        FriendEntry[] friends = new FriendEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            friends[i] = new FriendEntry(
                names[i] ?? string.Empty,
                i < online.Length && online[i] != 0,
                i < powers.Length ? Math.Max(100UL, powers[i]) : 100UL,
                i < classIds.Length ? classIds[i] : (byte)255,
                i < lastOnline.Length ? lastOnline[i] : 0L);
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
                    f = f with
                    {
                        Online = pkt.Online,
                        Power = pkt.Power > 0UL ? pkt.Power : f.Power,
                        ClassId = pkt.ClassId,
                        LastOnlineUnixSeconds = pkt.Online ? 0L : pkt.LastOnlineUnixSeconds,
                    };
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
        ulong[] powers = pkt.MemberPowers ?? [];
        byte[] classIds = pkt.MemberClassIds ?? [];
        long[] lastOnline = pkt.MemberLastOnlineUnixSeconds ?? [];
        GuildMemberEntry[] members = new GuildMemberEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            GuildRank rank = i < ranks.Length ? (GuildRank)ranks[i] : GuildRank.Member;
            members[i] = new GuildMemberEntry(
                names[i] ?? string.Empty,
                rank,
                i < online.Length && online[i] != 0,
                i < powers.Length ? Math.Max(100UL, powers[i]) : 100UL,
                i < classIds.Length ? classIds[i] : (byte)255,
                i < lastOnline.Length ? lastOnline[i] : 0L);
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
                GuildCreatedUnixSeconds = pkt.CreatedUnixSeconds,
                GuildNotice = pkt.Notice ?? string.Empty,
                GuildLeaderboardRank = pkt.LeaderboardRank,
                GuildTotalPower = pkt.TotalPower,
            });
        }
    }

    /// <summary>Takes the server-synced chat block list (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnBlockedList(BlockedList pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] raw = pkt.Names ?? [];
        string[] copy = new string[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            copy[i] = raw[i] ?? string.Empty;
        }

        Array.Sort(copy, StringComparer.OrdinalIgnoreCase);
        lock (_gate)
        {
            this.Publish(_snapshot with { BlockedPlayers = copy });
        }
    }

    /// <summary>Takes one page of the ranked guild directory and leaderboard (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildDirectorySync(GuildDirectorySync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        ushort[] ranks = pkt.Ranks ?? [];
        string[] names = pkt.Names ?? [];
        string[] tags = pkt.Tags ?? [];
        string[] leaders = pkt.LeaderNames ?? [];
        byte[] members = pkt.MemberCounts ?? [];
        byte[] online = pkt.OnlineCounts ?? [];
        byte[] maxMembers = pkt.MaxMembers ?? [];
        ulong[] totalPowers = pkt.TotalPowers ?? [];
        ulong[] avgPowers = pkt.AveragePowers ?? [];
        long[] created = pkt.CreatedUnixSeconds ?? [];
        string[] notices = pkt.Notices ?? [];
        uint[] renowns = pkt.Renowns ?? [];
        string[] appliedRaw = pkt.AppliedGuildTags ?? [];

        GuildDirectoryEntry[] entries = new GuildDirectoryEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            entries[i] = new GuildDirectoryEntry(
                i < ranks.Length ? ranks[i] : (ushort)(i + 1),
                names[i] ?? string.Empty,
                i < tags.Length ? tags[i] ?? string.Empty : string.Empty,
                i < leaders.Length ? leaders[i] ?? string.Empty : string.Empty,
                i < members.Length ? members[i] : (byte)0,
                i < online.Length ? online[i] : (byte)0,
                i < maxMembers.Length ? maxMembers[i] : (byte)SocialLimits.MaxGuildMembers,
                i < totalPowers.Length ? totalPowers[i] : 0UL,
                i < avgPowers.Length ? avgPowers[i] : 0UL,
                i < created.Length ? created[i] : 0L,
                i < notices.Length ? notices[i] ?? string.Empty : string.Empty,
                i < renowns.Length ? renowns[i] : 0U);
        }

        string[] applied = new string[appliedRaw.Length];
        for (int i = 0; i < appliedRaw.Length; i++)
        {
            applied[i] = appliedRaw[i] ?? string.Empty;
        }

        GuildDirectorySnapshot directory = new(
            pkt.Page,
            pkt.TotalGuilds,
            pkt.TotalAllGuilds,
            pkt.Sort,
            entries,
            applied);

        lock (_gate)
        {
            this.Publish(_snapshot with { Directory = directory });
        }
    }

    /// <summary>Takes pending join applications pushed to guild officers and the leader (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildApplicationsSync(GuildApplicationsSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] names = pkt.ApplicantNames ?? [];
        ulong[] powers = pkt.ApplicantPowers ?? [];
        byte[] classIds = pkt.ApplicantClassIds ?? [];
        byte[] online = pkt.ApplicantOnline ?? [];
        long[] appliedAt = pkt.AppliedUnixSeconds ?? [];
        GuildApplicationEntry[] entries = new GuildApplicationEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            entries[i] = new GuildApplicationEntry(
                names[i] ?? string.Empty,
                i < powers.Length ? Math.Max(100UL, powers[i]) : 100UL,
                i < classIds.Length ? classIds[i] : (byte)255,
                i < online.Length && online[i] != 0,
                i < appliedAt.Length ? appliedAt[i] : 0L);
        }

        lock (_gate)
        {
            this.Publish(_snapshot with { GuildApplications = entries });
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

    /// <summary>Forgets friends, guild, tags and the vault (the world session ended).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _tags.Clear();
            this.Publish(SocialSnapshot.Empty);
        }

        _vault.Reset();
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
