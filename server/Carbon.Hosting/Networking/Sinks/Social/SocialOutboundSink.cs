// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Hosting.Networking.Rows;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Hosting.Networking.Sinks.Social;

/// <summary>Friends, guilds (ADR-060) and the guild vault (ADR-085).</summary>
internal sealed class SocialOutboundSink : ISocialOutboundSink
{
    private readonly StreamSender _sender;

    public SocialOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildVaultChangedEventAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildVaultLogChangedEventAsync(conn, lines, _sender);
        }
    }

    internal static void PopulateGuildVaultChangedEvent(GuildVaultChangedEvent pkt, GuildVaultView view)
    {
        pkt.Result = view.Result;
        pkt.Level = view.Level;
        pkt.SlotCount = view.SlotCount;
        pkt.Donated = view.Donated;
        pkt.LevelGold = view.LevelGold;
        pkt.NextLevelGold = view.NextLevelGold;
        pkt.WithdrawalsLeft = view.WithdrawalsLeft;

        ItemSlotWire[] slots = new ItemSlotWire[view.Slots.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            (byte slot, ItemSlot item) = view.Slots[i];
            slots[i] = item.ToSlotWire(slot);
        }

        pkt.Slots = slots;
    }

    internal static void PopulateGuildVaultLogChangedEvent(GuildVaultLogChangedEvent pkt, IReadOnlyList<GuildVaultLogEntry> lines)
    {
        GuildVaultLogLineWire[] rows = new GuildVaultLogLineWire[lines.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            GuildVaultLogEntry line = lines[i];
            rows[i] = new GuildVaultLogLineWire
            {
                Name = line.CharacterName,
                Kind = line.Kind,
                ItemId = line.ItemId,
                Amount = line.Amount,
                AtUnixMs = line.AtUnixMs,
            };
        }

        pkt.Lines = rows;
    }

    private static async Task DispatchGuildVaultChangedEventAsync(IConnection connection, GuildVaultView view, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildVaultChangedEvent> lease = PacketFactory<GuildVaultChangedEvent>.Acquire();
            PopulateGuildVaultChangedEvent(lease.Value, view);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildVaultChangedEvent), ex);
        }
    }

    private static async Task DispatchGuildVaultLogChangedEventAsync(IConnection connection, IReadOnlyList<GuildVaultLogEntry> lines, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildVaultLogChangedEvent> lease = PacketFactory<GuildVaultLogChangedEvent>.Acquire();
            PopulateGuildVaultLogChangedEvent(lease.Value, lines);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildVaultLogChangedEvent), ex);
        }
    }

    /// <inheritdoc/>
    public void SendFriendListChangedEvent(ulong connectionId, FriendListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFriendListChangedEventAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, FriendWire shown)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchFriendPresenceChangedEventAsync(targets!, shown, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildChangedEventAsync(conn, info, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, GuildTagWire[] tags)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildTagsAsync(targets!, replace, tags, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildDirectoryAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildApplicationsAsync(targets!, view, _sender);
        }
    }

    private static async Task DispatchFriendListChangedEventAsync(IConnection connection, FriendListView view, StreamSender sender)
    {
        try
        {
            using PacketScope<FriendListChangedEvent> lease = PacketFactory<FriendListChangedEvent>.Acquire();
            FriendListChangedEvent pkt = lease.Value;
            pkt.Friends = view.Friends;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FriendListChangedEvent), ex);
        }
    }

    private static async Task DispatchFriendPresenceChangedEventAsync(List<IConnection> targets, FriendWire shown, StreamSender sender)
    {
        try
        {
            using PacketScope<FriendPresenceChangedEvent> lease = PacketFactory<FriendPresenceChangedEvent>.Acquire();
            FriendPresenceChangedEvent pkt = lease.Value;
            pkt.Friend = shown;
            await sender.BroadcastAsync(targets, pkt, nameof(FriendPresenceChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FriendPresenceChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchGuildChangedEventAsync(IConnection connection, GuildInfoView info, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildChangedEvent> lease = PacketFactory<GuildChangedEvent>.Acquire();
            GuildChangedEvent pkt = lease.Value;
            pkt.Name = info.Name;
            pkt.Tag = info.Tag;
            pkt.MyRank = info.MyRank;
            pkt.Members = info.Members;
            pkt.CreateCostGold = info.CreateCostGold;
            pkt.CreatedAtUnixMs = info.CreatedAtUnixMs;
            pkt.Notice = info.Notice;
            pkt.LeaderboardRank = info.LeaderboardRank;
            pkt.TotalPower = info.TotalPower;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildChangedEvent), ex);
        }
    }

    private static async Task DispatchGuildDirectoryAsync(IConnection connection, GuildDirectoryView view, StreamSender sender)
    {
        try
        {
            using PacketScope<ListGuildsReply> lease = PacketFactory<ListGuildsReply>.Acquire();
            ListGuildsReply pkt = lease.Value;
            pkt.Page = view.Page;
            pkt.TotalGuilds = view.TotalGuilds;
            pkt.TotalAllGuilds = view.TotalAllGuilds;
            pkt.Sort = view.Sort;
            pkt.Guilds = view.Guilds;
            pkt.AppliedGuildTags = view.AppliedGuildTags;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ListGuildsReply), ex);
        }
    }

    private static async Task DispatchGuildApplicationsAsync(List<IConnection> targets, GuildApplicationsView view, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildApplicationsChangedEvent> lease = PacketFactory<GuildApplicationsChangedEvent>.Acquire();
            GuildApplicationsChangedEvent pkt = lease.Value;
            pkt.Applicants = view.Applicants;
            await sender.BroadcastAsync(targets, pkt, nameof(GuildApplicationsChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildApplicationsChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchGuildTagsAsync(List<IConnection> targets, bool replace, GuildTagWire[] tags, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildTagsChangedEvent> lease = PacketFactory<GuildTagsChangedEvent>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Tags = tags;
            await sender.BroadcastAsync(targets, lease.Value, nameof(GuildTagsChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildTagsChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }
}
