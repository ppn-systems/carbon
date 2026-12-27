// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.C2S;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// Friends and guilds (ADR-060): sends <see cref="FriendCommand"/> and <see cref="GuildCommand"/>, and turns the
/// <see cref="FriendListChangedEvent"/>, <see cref="FriendPresenceChangedEvent"/>, <see cref="GuildChangedEvent"/> and <see cref="GuildTagsChangedEvent"/> pushes
/// (network thread) into an immutable <see cref="SocialSnapshot"/> and a name-to-tag map the UI reads.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="vaultReached">Told that the player reaches for the guild chest.</param>
/// <param name="titleOf">Gets the title id a player shows; absent in tools that show no titles.</param>
internal sealed class SocialSession(PacketOutbox outbox, Action vaultReached, Func<string, string>? titleOf = null) : SessionFeature, ISocialSession
{
    private readonly Func<string, string>? _titleOf = titleOf;
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Lock _gate = new();
    private readonly GuildTags _tags = new();
    private SocialSnapshot _snapshot = SocialSnapshot.Empty;
    private readonly GuildVaultSession _vault = new(outbox, vaultReached);

    /// <inheritdoc/>
    public IGuildVaultSession Vault => _vault;

    /// <inheritdoc/>
    public SocialSnapshot Snapshot => Volatile.Read(ref _snapshot);

    /// <inheritdoc/>
    public string GetPlayerTitle(string playerName) => _titleOf?.Invoke(playerName) ?? string.Empty;

    /// <inheritdoc/>
    public string GetGuildTag(string playerName)
    {
        lock (_gate)
        {
            return _tags.OfLocked(playerName);
        }
    }

    /// <inheritdoc/>
    public bool TryFriend(FriendAction action, string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName) || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<FriendCommand>(session, p =>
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

        _ = PacketOutbox.SendAsync<GuildCommand>(session, p =>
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

        _ = PacketOutbox.SendAsync<ListGuilds>(session, p =>
        {
            p.SearchQuery = searchQuery?.Trim() ?? string.Empty;
            p.Sort = sort;
            p.Page = page;
        });
        return true;
    }

    /// <summary>Takes a pushed friend list (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnFriendListChangedEvent(FriendListChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        FriendEntry[] friends = FriendBook.From(pkt);
        lock (_gate)
        {
            this.Publish(_snapshot with { Friends = friends });
        }
    }

    /// <summary>Takes a friend's presence change (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnFriendPresenceChangedEvent(FriendPresenceChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (FriendBook.After(_snapshot.Friends, pkt) is { } friends)
            {
                this.Publish(_snapshot with { Friends = friends });
            }
        }
    }

    /// <summary>Takes the pushed guild state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildChangedEvent(GuildChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        GuildMemberEntry[] members = GuildBook.Members(pkt);
        lock (_gate)
        {
            this.Publish(GuildBook.With(_snapshot, pkt, members));
        }
    }

    /// <summary>Takes the server-synced chat block list (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnBlockedListChangedEvent(BlockedListChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] blocked = FriendBook.Blocked(pkt);
        lock (_gate)
        {
            this.Publish(_snapshot with { BlockedPlayers = blocked });
        }
    }

    /// <summary>Takes one page of the ranked guild directory and leaderboard (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildDirectoryChangedEvent(GuildDirectoryChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        GuildDirectorySnapshot directory = GuildBook.Directory(pkt);
        lock (_gate)
        {
            this.Publish(_snapshot with { Directory = directory });
        }
    }

    /// <summary>Takes pending join applications pushed to guild officers and the leader (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildApplicationsChangedEvent(GuildApplicationsChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        GuildApplicationEntry[] entries = GuildBook.Applications(pkt);
        lock (_gate)
        {
            this.Publish(_snapshot with { GuildApplications = entries });
        }
    }

    /// <summary>Takes pushed guild tags (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnGuildTagsChangedEvent(GuildTagsChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            _tags.TakeLocked(pkt);
        }
    }

    /// <summary>Forgets friends, guild, tags and the vault (the world session ended).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _tags.ClearLocked();
            this.Publish(SocialSnapshot.Empty);
        }

        _vault.Reset();
    }

    private void Publish(SocialSnapshot next) => Volatile.Write(ref _snapshot, next with { Revision = _snapshot.Revision + 1 });

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<FriendListChangedEvent>(this.OnFriendListChangedEvent));
        subscriptions.Add(tcp.On<FriendPresenceChangedEvent>(this.OnFriendPresenceChangedEvent));
        subscriptions.Add(tcp.On<GuildChangedEvent>(this.OnGuildChangedEvent));
        subscriptions.Add(tcp.On<GuildVaultChangedEvent>(_vault.OnStatus));
        subscriptions.Add(tcp.On<GuildVaultLogChangedEvent>(_vault.OnLog));
        subscriptions.Add(tcp.On<GuildTagsChangedEvent>(this.OnGuildTagsChangedEvent));
        subscriptions.Add(tcp.On<BlockedListChangedEvent>(this.OnBlockedListChangedEvent));
        subscriptions.Add(tcp.On<GuildDirectoryChangedEvent>(this.OnGuildDirectoryChangedEvent));
        subscriptions.Add(tcp.On<GuildApplicationsChangedEvent>(this.OnGuildApplicationsChangedEvent));
    }
}
